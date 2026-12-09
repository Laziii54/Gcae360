using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CarScanner.Services.DataCollection;
using Microsoft.Data.Sqlite;

namespace CarScanner.Api.Services;

/// <summary>
/// "Which trouble codes do people meet that our catalog does not know?" - a demand list for the owner, nothing else.
///
/// For each (code, make, model) the store keeps how many DIFFERENT phones saw it. It never keeps a meaning, a guess, a
/// VIN, an account, an IP address or any free text: only the code, the make and model the scan read, a salted hash of the
/// device (so one person scanning ten times counts once) and two dates. The owner reads the list, looks the code up in a
/// source he trusts and adds it to the catalog by hand; nothing here ever writes to the catalog.
///
/// The app sends to this store only under the same opt-in consent as the rest of the data collection (the consent text
/// already names the make, model and trouble codes), and withdrawing consent removes what the device sent.
/// </summary>
public sealed class UnknownDtcStore
{
    public const int MaxCodesPerBatch = 30;
    public const int MaxRowsPerDevice = 2000;

    // Four characters after the system letter: powertrain/body/chassis/network, the second digit 0-3 (SAE J2012),
    // the rest hex. Anything else is not a trouble code and is dropped.
    private static readonly Regex CodePattern = new("^[PBCU][0-3][0-9A-F]{3}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly string _connectionString;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public UnknownDtcStore(IHostEnvironment env, IConfiguration config)
        : this(BackendDataPath.CreateConnectionString(BackendDataPath.ResolveDatabasePath(env, config)))
    {
    }

    public UnknownDtcStore(string connectionString)
    {
        _connectionString = connectionString;
        using var c = new SqliteConnection(_connectionString);
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = @"CREATE TABLE IF NOT EXISTS UnknownDtcSightings (
Code TEXT NOT NULL,
Make TEXT NOT NULL,
Model TEXT NOT NULL,
SourceHash TEXT NOT NULL,
FirstSeen TEXT NOT NULL,
LastSeen TEXT NOT NULL,
TimesSeen INTEGER NOT NULL DEFAULT 1,
PRIMARY KEY(Code, Make, Model, SourceHash));
CREATE INDEX IF NOT EXISTS IX_UnknownDtcSightings_Source ON UnknownDtcSightings(SourceHash);";
        cmd.ExecuteNonQuery();
    }

    /// <summary>The same device hashes differently here than anywhere else, so tables cannot be joined by it.</summary>
    public static string SourceHash(string deviceId)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes("unknown-dtc-source:" + deviceId));
        return Convert.ToHexString(bytes)[..32];
    }

    /// <summary>The upper-case code when the text is a well-formed trouble code (for example "P1E00"), otherwise null.</summary>
    public static string? NormalizeCode(string? value)
    {
        var code = (value ?? string.Empty).Trim().ToUpperInvariant();
        return CodePattern.IsMatch(code) ? code : null;
    }

    /// <summary>Returns (accepted, rejected).</summary>
    public async Task<(int Accepted, int Rejected)> AddAsync(UnknownDtcBatch batch, string deviceId, CancellationToken ct)
    {
        static string Cut(string? v, int max)
        {
            var t = (v ?? string.Empty).Trim();
            return t.Length > max ? t[..max] : t;
        }

        var items = batch.Items ?? new List<UnknownDtcItem>();
        var source = SourceHash(deviceId);
        var accepted = 0;
        var rejected = 0;
        var today = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");

        await _gate.WaitAsync(ct);
        try
        {
            await using var c = new SqliteConnection(_connectionString);
            await c.OpenAsync(ct);
            await using var tx = (SqliteTransaction)await c.BeginTransactionAsync(ct);

            await using (var count = c.CreateCommand())
            {
                count.Transaction = tx;
                count.CommandText = "SELECT COUNT(*) FROM UnknownDtcSightings WHERE SourceHash=$s";
                count.Parameters.AddWithValue("$s", source);
                if ((long)(await count.ExecuteScalarAsync(ct) ?? 0L) >= MaxRowsPerDevice)
                    return (0, items.Count);
            }

            var budget = MaxCodesPerBatch;
            foreach (var item in items)
            {
                var code = NormalizeCode(item.Code);
                var make = Cut(item.Make, 40).ToUpperInvariant();
                var model = Cut(item.Model, 60).ToUpperInvariant();

                // A code with no make is not a useful demand line; text that looks like a VIN is never kept.
                if (budget-- <= 0 || code is null || make.Length == 0 || make == "UNKNOWN" ||
                    CollectionSanitizer.LooksLikeVin(make) || CollectionSanitizer.LooksLikeVin(model))
                {
                    rejected++;
                    continue;
                }

                if (model == "UNKNOWN")
                    model = string.Empty;

                await using var upsert = c.CreateCommand();
                upsert.Transaction = tx;
                upsert.CommandText = @"INSERT INTO UnknownDtcSightings(Code,Make,Model,SourceHash,FirstSeen,LastSeen,TimesSeen)
VALUES($c,$mk,$md,$s,$t,$t,1)
ON CONFLICT(Code,Make,Model,SourceHash) DO UPDATE SET LastSeen=$t, TimesSeen=TimesSeen+1";
                upsert.Parameters.AddWithValue("$c", code);
                upsert.Parameters.AddWithValue("$mk", make);
                upsert.Parameters.AddWithValue("$md", model);
                upsert.Parameters.AddWithValue("$s", source);
                upsert.Parameters.AddWithValue("$t", today);
                await upsert.ExecuteNonQueryAsync(ct);
                accepted++;
            }

            await tx.CommitAsync(ct);
        }
        finally { _gate.Release(); }

        return (accepted, rejected);
    }

    /// <summary>The most often met codes first: how many different phones, then how recently.</summary>
    public async Task<IReadOnlyList<UnknownDtcRow>> TopAsync(int count, CancellationToken ct)
    {
        var rows = new List<UnknownDtcRow>();
        await using var c = new SqliteConnection(_connectionString);
        await c.OpenAsync(ct);
        await using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT Code,Make,Model,COUNT(*) AS Phones,MIN(FirstSeen),MAX(LastSeen)
FROM UnknownDtcSightings GROUP BY Code,Make,Model
ORDER BY Phones DESC, MAX(LastSeen) DESC, Code ASC LIMIT $n";
        cmd.Parameters.AddWithValue("$n", Math.Clamp(count, 1, 1000));
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            rows.Add(new UnknownDtcRow(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3), reader.GetString(4), reader.GetString(5)));
        return rows;
    }

    /// <summary>Consent withdrawn: remove what this device sent.</summary>
    public async Task<int> DeleteBySourceAsync(string deviceId, CancellationToken ct)
    {
        var source = SourceHash(deviceId);
        await _gate.WaitAsync(ct);
        try
        {
            await using var c = new SqliteConnection(_connectionString);
            await c.OpenAsync(ct);
            await using var cmd = c.CreateCommand();
            cmd.CommandText = "DELETE FROM UnknownDtcSightings WHERE SourceHash=$s";
            cmd.Parameters.AddWithValue("$s", source);
            return await cmd.ExecuteNonQueryAsync(ct);
        }
        finally { _gate.Release(); }
    }

    /// <summary>The owner has added the code to the catalog (or decided it is noise): drop the whole line.</summary>
    public async Task<int> DeleteLineAsync(string code, string make, string model, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            await using var c = new SqliteConnection(_connectionString);
            await c.OpenAsync(ct);
            await using var cmd = c.CreateCommand();
            cmd.CommandText = "DELETE FROM UnknownDtcSightings WHERE Code=$c AND Make=$mk AND Model=$md";
            cmd.Parameters.AddWithValue("$c", (code ?? string.Empty).Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("$mk", (make ?? string.Empty).Trim().ToUpperInvariant());
            cmd.Parameters.AddWithValue("$md", (model ?? string.Empty).Trim().ToUpperInvariant());
            return await cmd.ExecuteNonQueryAsync(ct);
        }
        finally { _gate.Release(); }
    }
}

public sealed record UnknownDtcItem(string? Code, string? Make, string? Model);

public sealed record UnknownDtcBatch(string? AppVersion, List<UnknownDtcItem>? Items);

public sealed record UnknownDtcRow(string Code, string Make, string Model, int Phones, string FirstSeen, string LastSeen);
