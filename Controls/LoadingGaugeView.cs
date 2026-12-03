namespace CarScanner.Controls;

/// <summary>
/// Tachometer-style ring for the opening screen: ticks, a track and a coloured arc that fills clockwise from the lower left
/// (<see cref="Progress"/> 0..1), plus a soft halo (<see cref="Halo"/> 0..1) for the end flash. The colours are set by the page from the theme.
/// </summary>
public sealed class LoadingGaugeView : GraphicsView
{
    private readonly GaugeDrawable _drawable = new();

    public LoadingGaugeView()
    {
        BackgroundColor = Colors.Transparent;
        InputTransparent = true;
        Drawable = _drawable;
    }

    public double Progress
    {
        get => _drawable.Progress;
        set
        {
            _drawable.Progress = Math.Clamp(value, 0, 1);
            Invalidate();
        }
    }

    public double Halo
    {
        get => _drawable.Halo;
        set
        {
            _drawable.Halo = Math.Clamp(value, 0, 1);
            Invalidate();
        }
    }

    public void SetColors(Color track, Color fill, Color tickMajor, Color tickMinor)
    {
        _drawable.Track = track;
        _drawable.Fill = fill;
        _drawable.TickMajor = tickMajor;
        _drawable.TickMinor = tickMinor;
        Invalidate();
    }

    private sealed class GaugeDrawable : IDrawable
    {
        public double Progress;
        public double Halo;
        public Color Track = Color.FromArgb("#DCDFE3");
        public Color Fill = Color.FromArgb("#1D5BD6");
        public Color TickMajor = Color.FromArgb("#5D636B");
        public Color TickMinor = Color.FromArgb("#DCDFE3");

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            var design = (float)LoadingGaugeGeometry.DesignSize;
            var scale = Math.Min(dirtyRect.Width, dirtyRect.Height) / design;
            if (scale <= 0f)
                return;

            canvas.SaveState();
            canvas.Translate((dirtyRect.Width - design * scale) / 2f, (dirtyRect.Height - design * scale) / 2f);
            canvas.Scale(scale, scale);
            canvas.StrokeLineJoin = LineJoin.Round;

            canvas.StrokeLineCap = LineCap.Butt;
            for (var i = 0; i < LoadingGaugeGeometry.TickCount; i++)
            {
                var tick = LoadingGaugeGeometry.Tick(i);
                canvas.StrokeColor = tick.Major ? TickMajor : TickMinor;
                canvas.StrokeSize = tick.Major ? 2.5f : 1.5f;
                canvas.DrawLine((float)tick.X1, (float)tick.Y1, (float)tick.X2, (float)tick.Y2);
            }

            canvas.StrokeLineCap = LineCap.Round;
            DrawArc(canvas, 1d, Track, 6f);
            if (Halo > 0.01d)
                DrawArc(canvas, 1d, Fill.WithAlpha(0.25f * (float)Halo), 16f);
            if (Progress > 0.002d)
                DrawArc(canvas, Progress, Fill, 6f);

            canvas.RestoreState();
        }

        private static void DrawArc(ICanvas canvas, double progress, Color color, float width)
        {
            var points = LoadingGaugeGeometry.ArcPoints(progress);
            var path = new PathF();
            path.MoveTo((float)points[0].X, (float)points[0].Y);
            for (var i = 1; i < points.Count; i++)
                path.LineTo((float)points[i].X, (float)points[i].Y);

            canvas.StrokeColor = color;
            canvas.StrokeSize = width;
            canvas.DrawPath(path);
        }
    }
}
