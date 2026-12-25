using Windows.UI;

namespace LabelMakerPro
{
    /// <summary>The place of a picture that is not there yet: a round mark with a young plant. Our own drawing.</summary>
    internal static class PictureMark
    {
        private const int Steps = 24;

        public static IEnumerable<PageItem> Make(MmRect box, Color colour)
        {
            var size = Math.Min(box.Width, box.Height);
            var (x, y) = (box.X + box.Width / 2, box.Y + box.Height / 2);
            var white = LabelColours.Paper;
            yield return Shape(colour, Enumerable.Range(0, 4 * Steps).Select(step =>
            {
                var (sin, cos) = Math.SinCos(step * Math.PI / (2 * Steps));
                return new MmPoint(0.5 * cos, 0.5 * sin);
            }));
            // The stem, and two leaves that start at its top.
            yield return Shape(white, new List<MmPoint> { new(-0.025, -0.04), new(0.025, -0.04), new(0.025, 0.28), new(-0.025, 0.28) });
            yield return Shape(white, Leaf(-1));
            yield return Shape(white, Leaf(1));

            // The points are in parts of the size, from the middle.
            ShapeItem Shape(Color fill, IEnumerable<MmPoint> points) =>
                new(points.Select(point => new MmPoint(x + point.X * size, y + point.Y * size)).ToList()) { Colour = fill };
        }

        private static IEnumerable<MmPoint> Leaf(int side)
        {
            var (start, end) = (new MmPoint(0, 0.02), new MmPoint(0.27 * side, -0.2));
            return Curve(start, new(0, -0.2), end).Concat(Curve(end, new(0.27 * side, 0.04), start));
        }

        private static IEnumerable<MmPoint> Curve(MmPoint from, MmPoint middle, MmPoint to)
        {
            for (var step = 0; step < Steps; step++)
            {
                var part = (double)step / Steps;
                var (a, b, c) = ((1 - part) * (1 - part), 2 * part * (1 - part), part * part);
                yield return new(a * from.X + b * middle.X + c * to.X, a * from.Y + b * middle.Y + c * to.Y);
            }
        }
    }
}
