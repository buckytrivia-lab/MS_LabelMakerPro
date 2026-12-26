namespace LabelMakerPro
{
    /// <summary>
    /// The page that shows if the labels will line up, for plain paper: every label of the sheet with its number, and a line
    /// of 100 mm. PDF programs and print shops often make pages a little smaller, and the line shows it.
    /// </summary>
    public static class TestPage
    {
        private const double LineLength = PrintSize.Line;
        private const double LineWidth = 0.2;

        // In points.
        private const double TitleSize = 11;
        private const double TextSize = 9;

        // In millimetres: from the top of the block to its line, and from one line of text to the next.
        private const double ToTitle = 5;
        private const double ToLine = 12;
        private const double ToText = 19.5;
        private const double TextStep = 4.4;

        /// <param name="size">Only for the words. <see cref="PrintSize.PutOn"/> comes later, as for labels.</param>
        public static PageDrawing Make(LabelSheet sheet, SheetMove move, PrintSize size)
        {
            var items = new List<PageItem>();
            foreach (var number in Enumerable.Range(1, sheet.Count))
            {
                var place = sheet.GetLabel(number, move.Right, move.Down);
                items.Add(LabelJob.Outline(sheet, place));
                items.Add(Number(sheet, number, place));
            }

            var texts = Messages.OnTestPage(move, size);
            var title = new TextItem(Messages.TestPageTitle(sheet), 0, 0, TitleSize, new(IsBold: true), TextSide.Centre);
            var lines = texts.Select(text => new TextItem(text, 0, 0, TextSize, Side: TextSide.Centre)).ToList();
            var width = lines.Append(title).Select(line => line.Width).Append(LineLength).Max() + 6;
            var height = ToText + (lines.Count - 1) * TextStep + 3;
            var (middle, top) = (sheet.PageWidth / 2, FindRoom(sheet, height) + move.Down);
            middle += move.Right;

            // White behind the text, so that it can be read over the lines of the labels.
            var (left, right, bottom) = (middle - width / 2, middle + width / 2, top + height);
            items.Add(new ShapeItem(new List<MmPoint> { new(left, top), new(right, top), new(right, bottom), new(left, bottom) }) { Colour = LabelColours.Paper });
            items.Add(title with { X = middle, Y = top + ToTitle });
            items.AddRange(Ruler(middle - LineLength / 2, top + ToLine));
            items.AddRange(lines.Select((line, index) => line with { X = middle, Y = top + ToText + index * TextStep }));
            return new(sheet.PageWidth, sheet.PageHeight, items);
        }

        private static TextItem Number(LabelSheet sheet, int number, MmRect place)
        {
            var small = Math.Min(place.Width, place.Height);
            var size = Math.Clamp(small * 0.6, 4, 12);
            var high = LabelFont.Millimetres(size) * 0.75;
            var room = Math.Min(2, small * 0.12);
            // In a circle there is no room in the corner.
            return sheet.Shape == LabelShape.Round
                ? new($"{number}", place.X + place.Width / 2, place.Y + small * 0.12 + high, size, Side: TextSide.Centre)
                : new($"{number}", place.X + room, place.Y + room + high, size);
        }

        // In the middle of a row of high labels, so that it hides no corner. Otherwise in the middle of the page.
        private static double FindRoom(LabelSheet sheet, double height)
        {
            var middle = sheet.PageHeight / 2;
            if (sheet.LabelHeight >= height + 2)
            {
                middle = Enumerable.Range(0, sheet.Rows).Select(row => sheet.TopMargin + row * sheet.StepDown + sheet.LabelHeight / 2)
                    .MinBy(row => Math.Abs(row - middle));
            }
            return middle - height / 2;
        }

        // With a mark every 10 mm. The middles of the outer marks are exactly 100 mm apart.
        private static IEnumerable<LineItem> Ruler(double left, double y)
        {
            const double half = LineWidth / 2;
            yield return new(left - half, y, left + LineLength + half, y, LineWidth);
            for (var mark = 0; mark <= 10; mark++)
            {
                var (x, length) = (left + mark * LineLength / 10, mark % 10 == 0 ? 2.5 : 1.2);
                yield return new(x, y - length, x, y + length, LineWidth);
            }
        }
    }
}
