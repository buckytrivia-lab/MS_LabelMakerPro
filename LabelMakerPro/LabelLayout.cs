using Windows.UI;

namespace LabelMakerPro
{
    public enum LabelView
    {
        /// <summary>For the printed page and the PDF: without the examples of empty fields.</summary>
        Print,

        /// <summary>For the Edit step: the same, with the examples in pale grey.</summary>
        Preview,

        /// <summary>For the Design step: the examples look like real words.</summary>
        Sample,
    }

    /// <summary>One label, ready to be drawn.</summary>
    /// <param name="Items">From the top left corner of the label.</param>
    /// <param name="TooLong">The fields whose text is shortened.</param>
    /// <param name="BarcodeProblem">Empty if there is no barcode. That is only a problem for the user if there should be one.</param>
    public sealed record DrawnLabel(
        LabelSheet Sheet, IReadOnlyList<PageItem> Items, IReadOnlySet<LabelField> TooLong, BarcodeProblem BarcodeProblem);

    /// <summary>
    /// Turns a design, the user's words and a label size into page items. Each design has a few arrangements, for wide,
    /// tall and round labels, and the first one with enough room is used. Nothing is ever stretched. The three views have
    /// everything at the same places. Call it on the UI thread.
    /// </summary>
    public sealed class LabelLayout
    {
        // All text sizes below are for a label of 63.5 x 38.1 mm. Others get larger or smaller text, up to these sizes.
        private const double BaseWidth = 63.5;
        private const double BaseHeight = 38.1;
        private const double LargestTitle = 96;
        private const double LargestText = 48;

        // Below this part of its normal size, a text looks for another arrangement with more room.
        private const double GoodText = 0.62;

        // Room between a barcode or panel and what is beside it.
        private const double Between = 2;

        // How high a barcode is, in parts of its width.
        private const double BarsHeight = 0.46;

        private readonly LabelDesign _design;
        private readonly LabelWords _words;
        private readonly LabelView _view;
        private readonly LabelSheet _sheet;
        private readonly double _width;
        private readonly double _height;
        private readonly double _edge;
        private readonly double _factor;
        private readonly Region _area;

        private readonly BarcodeKind _codeKind;
        private readonly string _codeText = "";
        private readonly bool _isCodeExample;
        private readonly BarcodeProblem _codeProblem = BarcodeProblem.Empty;
        // Null if the label has no barcode.
        private readonly (double Width, double Height)? _code;

        private LabelLayout(LabelDesign design, LabelWords words, LabelSheet sheet, LabelView view)
        {
            (_design, _words, _view, _sheet) = (design, words, view, sheet);
            (_width, _height) = (sheet.LabelWidth, sheet.LabelHeight);
            var (small, large) = (Math.Min(_width, _height), Math.Max(_width / BaseWidth, _height / BaseHeight));

            // About 2 mm, so that a small shift in the printer doesn't cut words. Tiny own sizes can't give so much.
            _edge = IsRound ? Math.Min(Math.Max(3, small * 0.06), small * 0.16) : Math.Min(Math.Max(2, small * 0.045), small * 0.16);
            _factor = Math.Pow(Math.Min(_width / BaseWidth, _height / BaseHeight), 0.75) * Math.Pow(large, 0.25);
            _area = new(new(_edge, _edge, _width - 2 * _edge, _height - 2 * _edge),
                new(_width / 2, _height / 2), IsRound ? _width / 2 - _edge : 0);

            if (design.CodeField is not { } field) return;
            _codeKind = words.KindIn(design);
            _codeProblem = Barcode.Check(_codeKind, words[field], out _codeText);
            if (_codeProblem == BarcodeProblem.None && Barcode.GetSmallest(_codeKind, _codeText) is null)
                _codeProblem = BarcodeProblem.TooLong;
            // No number, no barcode: the text gets its room. Only while nothing is typed at all, the example shows what
            // the design is for. While a number is still wrong, the example keeps the place for it.
            if (_codeProblem == BarcodeProblem.Empty && words.IsFilledIn(design)) return;
            if (_codeProblem != BarcodeProblem.None)
            {
                _isCodeExample = true;
                _codeText = Messages.Example(field, _design.Kind, _codeKind);
            }
            if (Barcode.GetSmallest(_codeKind, _codeText) is { } code) _code = (code.Width + 0.01, code.Height + 0.01);
        }

        private bool IsRound => _sheet.Shape == LabelShape.Round;
        private bool IsWide => !IsRound && _width / _height >= 2.2;
        private bool IsTall => !IsRound && _width / _height < 1.2;
        private bool HasCode => _code is not null;
        private MmRect Whole => new(0, 0, _width, _height);

        public static DrawnLabel Make(LabelDesign design, LabelWords words, LabelSheet sheet, LabelView view) =>
            new LabelLayout(design, words, sheet, view).Make();

        private DrawnLabel Make()
        {
            Arrangement? best = null;
            foreach (var arrange in Arrangements())
            {
                var next = arrange();
                if (best is null || next.IsBetterThan(best)) best = next;
                if (best.IsGood) break;
            }

            var problem = _codeProblem;
            if (HasCode && !best!.HasCode)
            {
                if (!_isCodeExample) problem = BarcodeProblem.DoesNotFit;
                // The words, without the barcode that has no room.
                best = new LabelLayout(this).Make(best);
            }
            return new(_sheet, best!.Items, best.TooLong, problem);
        }

        // The same label without its barcode.
        private LabelLayout(LabelLayout other)
        {
            (_design, _words, _view, _sheet) = (other._design, other._words, other._view, other._sheet);
            (_width, _height, _edge, _factor, _area) = (other._width, other._height, other._edge, other._factor, other._area);
        }

        private Arrangement Make(Arrangement old)
        {
            var best = old;
            foreach (var arrange in Arrangements())
            {
                var next = arrange();
                if (ReferenceEquals(best, old) || next.IsBetterThan(best)) best = next;
                if (best.IsGood) break;
            }
            return best;
        }

        // ---- The designs. The first arrangement that is good is used. ----

        private Func<Arrangement>[] Arrangements() => _design.Kind switch
        {
            DesignKind.Address => [() => Address(Math.Max(_edge, _width * 0.1)), () => Address(_edge)],
            DesignKind.PriceTag => !HasCode ? [PriceTagWords]
                : IsRound || IsTall ? [PriceTagStacked, PriceTagRow, PriceTagCompact]
                : IsWide ? [PriceTagBeside, PriceTagRow, PriceTagCompact, PriceTagStacked]
                : [PriceTagRow, PriceTagBeside, PriceTagCompact, PriceTagStacked],
            DesignKind.OfferTag => IsRound || IsTall ? [() => OfferTop(0.42), () => OfferTop(0.5)]
                : IsWide && HasCode ? [OfferWide, OfferLeft, () => OfferTop(0.42)]
                : [OfferLeft, () => OfferTop(0.42)],
            DesignKind.Barcode => [BarcodeBelow, BarcodeBeside],
            DesignKind.QrCode => !HasCode ? [QrWords] : IsRound || IsTall ? [QrBelow, QrBeside] : [QrBeside, QrBelow],
            DesignKind.NameBadge => [NameBadge],
            DesignKind.FileLabel => [IsRound ? FileRound : FileLabel],
            DesignKind.RoundJar => [() => RoundJar(1), () => RoundJar(0.4)],
            _ => HasCode && IsWide ? [BlankBeside, BlankBelow] : HasCode ? [BlankBelow, BlankBeside] : [BlankWords],
        };

        private Arrangement Address(double left)
        {
            var result = new Arrangement();
            var side = IsRound ? TextSide.Centre : TextSide.Left;
            var region = IsRound ? _area : _area.With(left, _area.Box.Y, _area.Box.Right, _area.Box.Bottom);
            result.Add(LabelStack.Make(region, side, [Text(LabelField.Address, 12.4, isFirstBold: true)]));
            return result;
        }

        private TextPart Name(double size = 13) => Text(LabelField.ProductName, size, isBold: true);

        private TextPart Details(double gap = 1.1, double size = 9) => Text(LabelField.Details, size, gap, colour: LabelColours.Details);

        private TextPart Price(double size, double gap = 0, Color? colour = null, Color? example = null) =>
            Text(LabelField.Price, size, gap, isBold: true, colour: colour, example: example, prefersOneLine: true);

        private TextSide UsualSide => IsRound || IsTall ? TextSide.Centre : TextSide.Left;

        private Arrangement PriceTagWords()
        {
            var result = new Arrangement();
            var region = UsualSide == TextSide.Left ? _area.With(Math.Max(_edge, _width * 0.065), _area.Box.Y, _area.Box.Right, _area.Box.Bottom) : _area;
            result.Add(LabelStack.Make(region, UsualSide, [Name(15), Details(1.1, 10), Price(30, 2.6)]));
            return result;
        }

        // The name on top, the barcode and the price side by side below it.
        private Arrangement PriceTagRow()
        {
            var result = new Arrangement();
            const double priceRoom = 10;
            var code = _code!.Value;
            var row = result.Add(LabelStack.Make(Indented(), TextSide.Left,
                [Name(), Details(), Space(code.Width + Between + priceRoom, code.Height, CodeHeight(0.45, _area), 3)]));
            if (row.Count == 0) return result;

            var most = Math.Min(row[0].Width * 0.54, _codeKind == BarcodeKind.Qr ? row[0].Height : double.MaxValue);
            var width = Math.Max(code.Width, Math.Min(most, row[0].Width - Between - priceRoom));
            AddCode(result, row[0] with { Width = width });
            result.Add(LabelStack.Make(new(new(row[0].X + width + Between, row[0].Y, row[0].Width - width - Between, row[0].Height)),
                TextSide.Centre, [Price(23)]));
            return result;
        }

        // The words on the left, the barcode on the right.
        private Arrangement PriceTagBeside()
        {
            var result = new Arrangement();
            if (Beside(result) is { } words)
                result.Add(LabelStack.Make(words, TextSide.Left, [Name(), Details(), Price(23, 2.2)]));
            return result;
        }

        private Arrangement PriceTagStacked()
        {
            var result = new Arrangement();
            Below(result, [Name(), Details(), Price(23, 2.2)], TextSide.Centre);
            return result;
        }

        // For small labels: the name and the price in one line.
        private Arrangement PriceTagCompact()
        {
            var result = new Arrangement();
            var line = LabelFont.Millimetres(LabelStack.SmallestText) * (LabelFont.Ascent(Words(LabelField.ProductName)) + LabelFont.Descent);
            var code = _code!.Value;
            var spaces = result.Add(LabelStack.Make(_area, TextSide.Left,
                [Space(12, line + 0.01, line * 2.2 * _factor), Details(0.4), Space(code.Width, code.Height, CodeHeight(0.45, _area), 1)]));
            if (spaces.Count == 0) return result;

            var top = spaces[0];
            var half = (top.Width - 1) * 0.6;
            result.Add(LabelStack.Make(new(top with { Width = half }), TextSide.Left, [Name()]));
            result.Add(LabelStack.Make(new(new(top.X + half + 1, top.Y, top.Width - half - 1, top.Height)), TextSide.Right, [Price(15)]));
            AddCode(result, spaces[1]);
            return result;
        }

        // Yellow on the left.
        private Arrangement OfferLeft()
        {
            var result = new Arrangement();
            // The words beside the panel don't have to start exactly at 2 mm.
            var gap = Math.Max(Between, _width * 0.049);
            var room = _width - _edge - gap - (_code?.Width ?? 0);
            var panel = Math.Min(_width * 0.41, room);
            if (panel < _width * 0.26) return result.Fail();

            AddPanel(result, new(0, 0, panel, _height), LabelColours.Offer);
            result.Add(LabelStack.Make(_area.With(_edge, _edge, panel - _edge, _height - _edge), TextSide.Centre, OfferWords()));
            AddProduct(result, _area.With(panel + gap, _edge, _width - _edge, _height - _edge), HasCode ? TextSide.Left : UsualSide);
            return result;
        }

        // Yellow on top.
        private Arrangement OfferTop(double part)
        {
            var result = new Arrangement();
            var panel = _height * part;
            if (_code is { } code)
            {
                // Enough below it for the barcode and two lines of small text.
                panel = Math.Min(panel, _height - _edge - Between - code.Height - 5);
                if (panel < _edge + 7) return result.Fail();
            }

            AddPanel(result, new(0, 0, _width, panel), LabelColours.Offer);
            // At the very top of a circle there is no room for a word.
            var top = IsRound ? _edge + _height * 0.05 : _edge;
            result.Add(LabelStack.Make(_area.With(_edge, top, _width - _edge, panel - Between / 2), TextSide.Centre, OfferWords()));
            AddProduct(result, _area.With(_edge, panel + Between / 2, _width - _edge, _height - _edge), TextSide.Centre);
            return result;
        }

        // Yellow on the left, the barcode on the right and the words between them.
        private Arrangement OfferWide()
        {
            var result = new Arrangement();
            var panel = _width * 0.3;
            var code = Math.Max(_code!.Value.Width, _width * 0.34);
            var left = panel + Math.Max(Between, _width * 0.03);
            var right = _width - _edge - code - Between;
            if (right - left < 15 || _code.Value.Height > _area.Box.Height) return result.Fail();

            AddPanel(result, new(0, 0, panel, _height), LabelColours.Offer);
            result.Add(LabelStack.Make(_area.With(_edge, _edge, panel - _edge, _height - _edge), TextSide.Centre, OfferWords()));
            result.Add(LabelStack.Make(_area.With(left, _edge, right, _height - _edge), TextSide.Left, [Name(), Details()]));
            AddCode(result, new(right + Between, _edge, code, _area.Box.Height));
            return result;
        }

        private StackPart[] OfferWords()
        {
            var before = $"{_words[LabelField.BeforeWord].Trim()} {Words(LabelField.OldPrice)}".Trim();
            var (colour, example) = (LabelColours.OnOffer, LabelColours.ExampleOnOffer);
            var old = Text(LabelField.OldPrice, 9.7, 2.2, colour: colour, example: example, text: before);
            return
            [
                Text(LabelField.OfferWord, 10, isBold: true, colour: colour, example: example, spacing: 0.13),
                Price(23, 4.2, LabelColours.OfferPrice, example),
                new RulePart { Gap = 3.4 * _factor, Colour = old.Colour, IsHidden = old.IsHidden },
                old,
            ];
        }

        // The name and details of an offer, with the barcode below them.
        private void AddProduct(Arrangement result, Region region, TextSide side)
        {
            if (HasCode) Below(result, [Name(), Details()], side, region, 3.6);
            else result.Add(LabelStack.Make(region, side, [Name(14), Details(1.1, 10)]));
        }

        private Arrangement BarcodeBelow()
        {
            var result = new Arrangement();
            if (HasCode) Below(result, [Name(10.5)], TextSide.Centre, gap: 3, part: 0.62);
            else result.Add(LabelStack.Make(_area, TextSide.Centre, [Name(20)]));
            return result;
        }

        private Arrangement BarcodeBeside()
        {
            var result = new Arrangement();
            if (!HasCode) return BarcodeBelow();
            if (Beside(result) is { } words) result.Add(LabelStack.Make(words, TextSide.Left, [Name(12)]));
            return result;
        }

        private TextPart[] QrLines(double scale) =>
        [
            Text(LabelField.QrLine1, 13.5 * scale, isBold: true),
            Text(LabelField.QrLine2, 8 * scale, 1.6, colour: LabelColours.Details),
            Text(LabelField.QrLine3, 8 * scale, 0.5, colour: LabelColours.Details),
        ];

        private Arrangement QrWords()
        {
            var result = new Arrangement();
            result.Add(LabelStack.Make(_area, TextSide.Centre, QrLines(1.4)));
            return result;
        }

        private Arrangement QrBeside()
        {
            var result = new Arrangement();
            var side = Math.Min(_area.Box.Height, _area.Box.Width * 0.55);
            var smallest = _code!.Value.Width;
            if (IsRound || side < smallest || _area.Box.Width - side < 10) return result.Fail();

            AddCode(result, new(_edge, _edge, side, _area.Box.Height));
            result.Add(LabelStack.Make(_area.With(_edge + side, _edge, _width - _edge, _height - _edge), TextSide.Left, QrLines(1)));
            return result;
        }

        private Arrangement QrBelow()
        {
            var result = new Arrangement();
            var code = _code!.Value;
            var height = Math.Min(_area.Box.Height * 0.6, _area.Box.Width);
            var spaces = result.Add(LabelStack.Make(_area, TextSide.Centre,
                [Space(code.Width, code.Height, height), .. QrLines(1)]));
            if (spaces.Count > 0) AddCode(result, spaces[0]);
            return result;
        }

        private Arrangement NameBadge()
        {
            var result = new Arrangement();
            var smallestLine = LabelFont.Millimetres(LabelStack.SmallestText) * (LabelFont.Ascent(Words(LabelField.BadgeHeading)) + LabelFont.Descent);
            var band = Math.Max(_height * (IsRound ? 0.3 : 0.235), _edge + smallestLine + 0.3);
            AddPanel(result, new(0, 0, _width, band), LabelColours.Band);

            // In the middle of the band if that is far enough from the edge of the label.
            var bottom = !IsRound && band - 2 * _edge >= smallestLine ? band - _edge : band - 0.3;
            result.Add(LabelStack.Make(_area.With(_edge, _edge, _width - _edge, bottom), TextSide.Centre,
            [
                Text(LabelField.BadgeHeading, 10, isBold: true, colour: LabelColours.OnBand, example: LabelColours.ExampleOnBand, spacing: 0.1),
            ]));
            result.Add(LabelStack.Make(_area.With(_edge, band + 0.5, _width - _edge, _height - _edge), TextSide.Centre,
            [
                Text(LabelField.BadgeName, 26, isBold: true),
                Text(LabelField.BadgeLine, 11, 1.2, colour: LabelColours.Details),
            ]));
            return result;
        }

        private TextPart[] FileWords() =>
        [
            Text(LabelField.FileHeading, 9.6, isBold: true, colour: LabelColours.Heading, spacing: 0.1),
            Text(LabelField.FileTitle, 18, 1.4, isBold: true),
            Text(LabelField.FileLine, 11, 2),
        ];

        private Arrangement FileLabel()
        {
            var result = new Arrangement();
            var strip = Math.Clamp(_width * 0.08, Math.Min(3, _width * 0.1), 14);
            AddPanel(result, new(0, 0, strip, _height), LabelColours.Strip);
            result.Add(LabelStack.Make(
                _area.With(strip + Math.Max(_edge, _width * 0.07), _edge, _width - _edge, _height - _edge), TextSide.Left, FileWords()));
            return result;
        }

        // A strip on the left would leave too little room in a circle.
        private Arrangement FileRound()
        {
            var result = new Arrangement();
            var strip = _height * 0.16;
            AddPanel(result, new(0, 0, _width, strip), LabelColours.Strip);
            result.Add(LabelStack.Make(_area.With(_edge, strip + 1, _width - _edge, _height - _edge), TextSide.Centre, FileWords()));
            return result;
        }

        /// <param name="loose">Less for small labels: then the lines are nearer to the middle, where a circle has more room.</param>
        private Arrangement RoundJar(double loose)
        {
            var result = new Arrangement();
            // On a rectangular label, a circle in the middle.
            var radius = Math.Min(_width, _height) / 2 - Math.Min(2, _edge);
            var middle = new MmPoint(_width / 2, _height / 2);
            result.Items.Add(new OutlineItem(new(middle.X - radius, middle.Y - radius, 2 * radius, 2 * radius), LabelShape.Round, 0,
                Math.Clamp(0.012 * radius, 0.2, 0.8)) { Colour = LabelColours.Ink });

            var inside = radius - Math.Min(1.5 + radius * 0.03, radius * 0.25);
            var region = new Region(new(middle.X - inside, middle.Y - inside, 2 * inside, 2 * inside), middle, inside);
            result.Add(LabelStack.Make(region, TextSide.Centre,
            [
                Text(LabelField.JarHeading, 8, colour: LabelColours.Heading, spacing: 0.1 * loose),
                Text(LabelField.JarName, loose < 1 ? 13 : 19, 2 * loose, isBold: true),
                Text(LabelField.JarLine, 8.5, 2.4 * loose, colour: LabelColours.Details),
            ]));
            return result;
        }

        private TextPart BlankText(double size) => Text(LabelField.BlankText, size);

        private Arrangement BlankWords()
        {
            var result = new Arrangement();
            result.Add(LabelStack.Make(_area, TextSide.Centre, [BlankText(15)]));
            return result;
        }

        private Arrangement BlankBelow()
        {
            var result = new Arrangement();
            Below(result, [BlankText(13)], TextSide.Centre);
            return result;
        }

        private Arrangement BlankBeside()
        {
            var result = new Arrangement();
            if (Beside(result) is { } words) result.Add(LabelStack.Make(words, TextSide.Centre, [BlankText(13)]));
            return result;
        }

        // ---- Parts of the arrangements ----

        // A little more room on the left, but not if a barcode needs it.
        private Region Indented()
        {
            var left = Math.Max(_edge, _width * 0.045);
            return _area.With(left, _area.Box.Y, _area.Box.Right, _area.Box.Bottom);
        }

        /// <summary>Words with the barcode below them.</summary>
        /// <param name="part">How much of the height the barcode should have.</param>
        private void Below(Arrangement result, TextPart[] words, TextSide side, Region? region = null, double gap = 2.5, double part = 0.45)
        {
            var code = _code!.Value;
            region ??= _area;
            var spaces = result.Add(LabelStack.Make(region, side,
                [.. words, Space(code.Width, code.Height, CodeHeight(part, region), gap)]));
            if (spaces.Count > 0) AddCode(result, spaces[0]);
        }

        /// <summary>The barcode on the right.</summary>
        /// <returns>The room for the words. Null if there is not enough.</returns>
        private Region? Beside(Arrangement result)
        {
            var code = _code!.Value;
            var area = Indented();
            var width = Math.Max(code.Width, Math.Min(area.Box.Width * 0.46, _codeKind == BarcodeKind.Qr ? area.Box.Height : double.MaxValue));
            if (IsRound || area.Box.Width - width - Between < 12 || code.Height > area.Box.Height)
            {
                result.Fail();
                return null;
            }
            AddCode(result, new(area.Box.Right - width, area.Box.Y, width, area.Box.Height));
            return area.With(area.Box.X, area.Box.Y, area.Box.Right - width - Between, area.Box.Bottom);
        }

        // The bars can't get wider than allowed, so more height would only be empty.
        private double CodeHeight(double part, Region region)
        {
            var height = region.Box.Height * part;
            if (_codeKind == BarcodeKind.Qr) return Math.Min(height, region.Box.Width);
            var widest = Barcode.Make(_codeKind, _codeText, new(0, 0, region.Box.Width, region.Box.Height)).Box.Width;
            return widest > 0 ? Math.Min(height, widest * BarsHeight) : height;
        }

        private SpacePart Space(double smallestWidth, double smallestHeight, double height, double gap = 0) => new()
        {
            SmallestWidth = smallestWidth, SmallestHeight = smallestHeight, Height = Math.Max(smallestHeight, height), Gap = gap * _factor,
        };

        private void AddPanel(Arrangement result, MmRect box, Color colour) =>
            result.Items.Add(LabelPanel.Make(Whole, _sheet.Shape, _sheet.CornerRadius, box, colour));

        private void AddCode(Arrangement result, MmRect space)
        {
            // On a large label the bars would become much too high.
            var bars = Barcode.Make(_codeKind, _codeText, space);
            if (bars.IsGood && _codeKind != BarcodeKind.Qr)
            {
                var height = Math.Clamp(bars.Box.Width * BarsHeight, Math.Min(_code!.Value.Height, space.Height), space.Height);
                bars = Barcode.Make(_codeKind, _codeText, space with { Y = space.Y + (space.Height - height) / 2, Height = height });
            }
            if (!bars.IsGood)
            {
                result.Fail();
                return;
            }

            result.HasCode = true;
            if (_isCodeExample && _view == LabelView.Print) return;
            var isPale = _isCodeExample && _view == LabelView.Preview;
            result.Items.AddRange(isPale ? bars.Items.Select(item => item with { Colour = LabelColours.Example }) : bars.Items);
        }

        /// <summary>The words of a field, or its example.</summary>
        private string Words(LabelField field) => Clean(_words.IsEmpty(field) ? Messages.Example(field, _design.Kind, _codeKind) : _words[field]);

        // Tabs and other signs without a picture look different in every output.
        private static string Clean(string text) => string.Concat(text.Select(letter => char.IsControl(letter) ? ' ' : letter)).Trim();

        private TextPart Text(
            LabelField field, double size, double gap = 0, bool isBold = false, bool isFirstBold = false, Color? colour = null,
            Color? example = null, double spacing = 0, bool prefersOneLine = false, string? text = null)
        {
            var isExample = _words.IsEmpty(field);
            List<string> lines;
            if (LabelDesign.HasLines(field))
            {
                var typed = isExample ? Messages.Example(field, _design.Kind, _codeKind) : _words[field];
                lines = [.. typed.ReplaceLineEndings("\n").Split('\n').Select(Clean)];
                while (lines.Count > 1 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
                while (lines.Count > 1 && lines[0].Length == 0) lines.RemoveAt(0);
                if (field == LabelField.Address) lines.RemoveAll(line => line.Length == 0);
            }
            else
            {
                lines = [text ?? Words(field)];
            }

            return new()
            {
                Field = field,
                Lines = [.. lines.Select((line, index) => new TextLine(line, isBold || isFirstBold && index == 0))],
                Size = Math.Min(size * _factor, size >= 13 ? LargestTitle : LargestText),
                Gap = gap * _factor,
                Colour = isExample && _view == LabelView.Preview ? example ?? LabelColours.Example : colour ?? LabelColours.Ink,
                Spacing = spacing,
                PrefersOneLine = prefersOneLine,
                IsExample = isExample,
                IsHidden = isExample && _view == LabelView.Print,
            };
        }

        /// <summary>One way to fill the label, and how well it went.</summary>
        private sealed class Arrangement
        {
            public List<PageItem> Items { get; } = [];
            public HashSet<LabelField> TooLong { get; } = [];
            public bool HasCode { get; set; }
            private bool IsWrong { get; set; }
            private double Smallest { get; set; } = 1;

            public bool IsGood => !IsWrong && TooLong.Count == 0 && Smallest >= GoodText;

            /// <returns>The places of the SpaceParts, none if they don't fit.</returns>
            public List<MmRect> Add(StackResult stack)
            {
                Items.AddRange(stack.Items);
                TooLong.UnionWith(stack.TooLong);
                Smallest = Math.Min(Smallest, stack.Smallest);
                if (!stack.Fits) IsWrong = true;
                return stack.Fits ? stack.Spaces : [];
            }

            /// <summary>There is no room for the barcode in this arrangement.</summary>
            public Arrangement Fail()
            {
                IsWrong = true;
                HasCode = false;
                return this;
            }

            public bool IsBetterThan(Arrangement other)
            {
                if (IsWrong != other.IsWrong) return !IsWrong;
                if (TooLong.Count != other.TooLong.Count) return TooLong.Count < other.TooLong.Count;
                return Smallest > other.Smallest;
            }
        }
    }
}
