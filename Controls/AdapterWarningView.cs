namespace CarScanner.Controls;

/// <summary>
/// Small flat picture of an OBD2 adapter with a weak (partly lit) signal, drawn in code so it needs no image
/// file and looks the same on Android and iOS. Used by the one-time "adapter quality" notice.
/// </summary>
public sealed class AdapterWarningView : GraphicsView
{
    public AdapterWarningView()
    {
        BackgroundColor = Colors.Transparent;
        Drawable = new AdapterDrawable();
        WidthRequest = 280;
        HeightRequest = 140;
        HorizontalOptions = LayoutOptions.Center;
        SemanticProperties.SetDescription(
            this,
            CarScanner.Services.OBD.ObdLang.L("სუსტი სიგნალის მქონე OBD2 ადაპტერი", "OBD2 adapter with a weak signal"));
    }

    private sealed class AdapterDrawable : IDrawable
    {
        // The picture is laid out on a 300 x 150 sheet and scaled to fit the view.
        private const float SheetWidth = 300f;
        private const float SheetHeight = 150f;

        private static readonly Color Amber = Color.FromArgb("#F59E0B");
        private static readonly Color Body = Color.FromArgb("#1F2B44");
        private static readonly Color Outline = Color.FromArgb("#3E4E6F");
        private static readonly Color Cable = Color.FromArgb("#3B4A68");
        private static readonly Color Label = Color.FromArgb("#2C3B5C");
        private static readonly Color LedOff = Color.FromArgb("#33425F");
        private static readonly Color Connector = Color.FromArgb("#2A3753");
        private static readonly Color Pin = Color.FromArgb("#8EA0C2");

        public void Draw(ICanvas canvas, RectF rect)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            var scale = Math.Min(rect.Width / SheetWidth, rect.Height / SheetHeight);

            canvas.SaveState();
            canvas.Translate(
                rect.X + (rect.Width - SheetWidth * scale) / 2f,
                rect.Y + (rect.Height - SheetHeight * scale) / 2f);
            canvas.Scale(scale, scale);
            canvas.StrokeLineCap = LineCap.Round;

            // Soft amber glow behind the adapter.
            canvas.FillColor = Amber.WithAlpha(0.14f);
            canvas.FillCircle(150f, 82f, 60f);

            // Signal arcs: the two inner ones lit, the outer one faded (weak signal).
            canvas.StrokeSize = 5f;
            canvas.StrokeColor = Amber;
            DrawSignalArc(canvas, 28f);
            DrawSignalArc(canvas, 46f);
            canvas.StrokeColor = Amber.WithAlpha(0.35f);
            DrawSignalArc(canvas, 62f);

            // Cable leaving the left side of the adapter.
            var cable = new PathF();
            cable.MoveTo(92f, 92f);
            cable.CurveTo(70f, 92f, 70f, 118f, 48f, 118f);
            canvas.StrokeSize = 6f;
            canvas.StrokeColor = Cable;
            canvas.DrawPath(cable);

            // Adapter body.
            canvas.FillColor = Body;
            canvas.FillRoundedRectangle(92f, 66f, 118f, 58f, 13f);
            canvas.StrokeSize = 2f;
            canvas.StrokeColor = Outline;
            canvas.DrawRoundedRectangle(92f, 66f, 118f, 58f, 13f);

            canvas.FillColor = Label;
            canvas.FillRoundedRectangle(104f, 108f, 62f, 8f, 4f);

            // LEDs: only the first one is on.
            canvas.FillColor = Amber;
            canvas.FillCircle(110f, 82f, 5f);
            canvas.FillColor = LedOff;
            canvas.FillCircle(128f, 82f, 5f);
            canvas.FillCircle(146f, 82f, 5f);

            // OBD connector on the right.
            var connector = new PathF();
            connector.MoveTo(210f, 74f);
            connector.LineTo(240f, 66f);
            connector.LineTo(240f, 124f);
            connector.LineTo(210f, 116f);
            connector.Close();
            canvas.FillColor = Connector;
            canvas.FillPath(connector);
            canvas.StrokeSize = 2f;
            canvas.StrokeColor = Outline;
            canvas.DrawPath(connector);

            canvas.FillColor = Pin;
            canvas.FillRoundedRectangle(222f, 78f, 9f, 5f, 2f);
            canvas.FillRoundedRectangle(222f, 91f, 9f, 5f, 2f);
            canvas.FillRoundedRectangle(222f, 104f, 9f, 5f, 2f);

            canvas.RestoreState();
        }

        /// <summary>
        /// Arc above the adapter, centred on (150, 68), 90 degrees wide. MAUI angles: 0 = 3 o'clock, counter-clockwise
        /// positive, so 135 to 45 clockwise runs over the top.
        /// </summary>
        private static void DrawSignalArc(ICanvas canvas, float radius) =>
            canvas.DrawArc(150f - radius, 68f - radius, radius * 2f, radius * 2f, 135f, 45f, true, false);
    }
}
