using Windows.UI;

namespace LabelMakerPro
{
    /// <summary>Coloured parts of a label. They end exactly at its edge and follow its round corners.</summary>
    public static class LabelPanel
    {
        // The sides are so short that they are never more than 0.005 mm away from the real curve.
        private const int StepsInCorner = 30;

        /// <summary>The part of the label that is inside the box.</summary>
        /// <param name="label">The whole label.</param>
        public static ShapeItem Make(MmRect label, LabelShape shape, double cornerRadius, MmRect box, Color colour)
        {
            var points = Outline(label, shape, cornerRadius);
            points = Cut(points, point => point.X - box.X);
            points = Cut(points, point => box.Right - point.X);
            points = Cut(points, point => point.Y - box.Y);
            points = Cut(points, point => box.Bottom - point.Y);
            return new(points) { Colour = colour };
        }

        private static List<MmPoint> Outline(MmRect label, LabelShape shape, double cornerRadius)
        {
            var most = Math.Min(label.Width, label.Height) / 2;
            var radius = shape == LabelShape.Round ? most : Math.Min(cornerRadius, most);
            if (radius <= 0) return [new(label.X, label.Y), new(label.Right, label.Y), new(label.Right, label.Bottom), new(label.X, label.Bottom)];

            var points = new List<MmPoint>();
            // From the left side over the top, clockwise.
            Corner(label.X + radius, label.Y + radius, 180);
            Corner(label.Right - radius, label.Y + radius, 270);
            Corner(label.Right - radius, label.Bottom - radius, 0);
            Corner(label.X + radius, label.Bottom - radius, 90);
            return points;

            void Corner(double x, double y, double start)
            {
                for (var step = 0; step <= StepsInCorner; step++)
                {
                    var (sin, cos) = Math.SinCos((start + step * 90.0 / StepsInCorner) * Math.PI / 180);
                    points.Add(new(x + radius * cos, y + radius * sin));
                }
            }
        }

        // Keeps the side where the distance is positive.
        private static List<MmPoint> Cut(List<MmPoint> points, Func<MmPoint, double> distance)
        {
            var kept = new List<MmPoint>();
            for (var i = 0; i < points.Count; i++)
            {
                var (from, to) = (points[i], points[(i + 1) % points.Count]);
                var (before, after) = (distance(from), distance(to));
                if (before >= 0) kept.Add(from);
                if (before >= 0 != after >= 0)
                {
                    var part = before / (before - after);
                    kept.Add(new(from.X + (to.X - from.X) * part, from.Y + (to.Y - from.Y) * part));
                }
            }
            return kept;
        }
    }
}
