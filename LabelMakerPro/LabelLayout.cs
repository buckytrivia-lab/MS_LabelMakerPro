using Windows.System.UserProfile;
using Windows.UI;

namespace LabelMakerPro
{
    public enum LabelView
    {
        /// <summary>For the printed page and the PDF: without the examples of empty fields.</summary>
        Print,

        /// <summary>For the Edit step: the same, but with pale examples while nothing is typed.</summary>
        Preview,

        /// <summary>For the Design step: the examples look like real words.</summary>
        Sample,
    }

    /// <summary>One label, ready to be drawn.</summary>
    /// <param name="Items">From the top left corner of the label.</param>
    /// <param name="TooLong">The fields whose text is shortened.</param>
    /// <param name="BarcodeProblem">Empty if there is no barcode. That is only a problem for the user if there should be one.</param>
    /// <param name="Texts">The words that are on the label, by field.</param>
    public sealed record DrawnLabel(
        LabelSheet Sheet, IReadOnlyList<PageItem> Items, IReadOnlySet<LabelField> TooLong, BarcodeProblem BarcodeProblem,
        IReadOnlyDictionary<LabelField, DrawnText> Texts)
    {
        /// <summary>The coloured part of the design. Null if there is none on this label.</summary>
        public MmRect? Part { get; init; }

        public Color PartColour { get; init; }

        /// <summary>The user's picture, or the place for it.</summary>
        public MmRect? Picture { get; init; }

        /// <summary>There was not enough room for the size of the picture that the user has chosen.</summary>
        public bool IsPictureSmaller { get; init; }

        /// <summary>No font on this PC has some of the letters of a field.</summary>
        /// <param name="words">Those of this label.</param>
        public bool IsMissing(LabelWords words, LabelField field) =>
            // The word before the old price is drawn together with it.
            !words.IsEmpty(field) && LabelDesign.PartsOf(field == LabelField.BeforeWord ? LabelField.OldPrice : field)
                .Any(part => Texts.GetValueOrDefault(part) is { IsMissing: true });
    }

    /// <summary>The words of one field, with the look that they have now.</summary>
    /// <param name="Colour">The one that is printed.</param>
    /// <param name="IsSmaller">There was not enough room for the size that the user has chosen.</param>
    /// <param name="IsMissing">No font on this PC has some of the letters.</param>
    /// <param name="OtherFont">The font for letters that the chosen one doesn't have. Null if there are none.</param>
    public sealed record DrawnText(
        MmRect Box, double Size, TextSide Side, LabelFace Face, Color Colour, bool IsSmaller, bool IsMissing, string? OtherFont);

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
        private readonly LabelLook _look;
        private readonly LabelView _view;
        private readonly LabelSheet _sheet;
        private readonly double _width;
        private readonly double _height;
        private readonly double _edge;
        private readonly double _factor;
        private readonly Region _area;
        private readonly HanStyle _han;

        // Nothing is typed yet, so the examples show what the design is for.
        private readonly bool _hasExamples;

        // Less than 1 if the picture has to be smaller than the user wants.
        private double _pictureScale = 1;

        private readonly BarcodeKind _codeKind;
        private readonly string _codeText = "";
        private readonly bool _isCodeExample;
        private readonly BarcodeProblem _codeProblem = BarcodeProblem.Empty;
        // Null if the label has no barcode.
        private readonly (double Width, double Height)? _code;

        private LabelLayout(LabelDesign design, LabelWords words, LabelLook look, LabelSheet sheet, LabelView view)
        {
            (_design, _words, _look, _view, _sheet) = (design, words, look, view, sheet);
            _hasExamples = !words.IsFilledIn(design) && !IsOnlyPicture;
            _han = GetHan();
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
            // No number, no barcode: the text gets its room. While a number is still wrong, the example keeps the place for
            // it. The blank label never has an example: it would look like the barcode label.
            if (_codeProblem == BarcodeProblem.Empty && (!_hasExamples || design.Kind == DesignKind.Blank)) return;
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
        private bool HasPicture => _look.Picture is not null || _design.HasPicturePlace;

        // A blank label can also have just a picture.
        private bool IsOnlyPicture => _design.Kind == DesignKind.Blank && _look.Picture is not null;

        private Color PartColour(Color usual) => _look.PartColour ?? usual;

        /// <summary>There is something to print.</summary>
        public static bool HasContent(LabelDesign design, LabelWords words, LabelLook look) =>
            words.IsFilledIn(design) || design.Kind == DesignKind.Blank && look.Picture is not null;

        public static DrawnLabel Make(LabelDesign design, LabelWords words, LabelLook look, LabelSheet sheet, LabelView view) =>
            new LabelLayout(design, words, look, sheet, view).Make();

        private DrawnLabel Make()
        {
            var best = FindBest();
            var problem = _codeProblem;
            if (HasCode && !best.HasCode)
            {
                if (!_isCodeExample)
                {
                    problem = _look.Picture is not null && new LabelLayout(_design, _words, _look with { Picture = null }, _sheet, _view).FindBest().HasCode
                        ? BarcodeProblem.NoRoomBesidePicture
                        : BarcodeProblem.DoesNotFit;
                }
                // The words, without the barcode that has no room.
                best = new LabelLayout(this).FindBest();
            }
            if (_look.HasBorder) AddBorder(best);
            return new(_sheet, best.Items, best.TooLong, problem, best.Words.ToDictionary(pair => pair.Key, pair => Describe(pair.Key, pair.Value, best)))
            {
                Part = best.Part, PartColour = best.PartColour, Picture = best.Picture, IsPictureSmaller = best.IsPictureSmaller,
            };
        }

        // The same label without its barcode.
        private LabelLayout(LabelLayout other)
        {
            (_design, _words, _look, _view, _sheet) = (other._design, other._words, other._look, other._view, other._sheet);
            (_width, _height, _edge, _factor, _area) = (other._width, other._height, other._edge, other._factor, other._area);
            (_han, _hasExamples) = (other._han, other._hasExamples);
        }

        // If there is too little room beside the picture, the picture gets smaller.
        private Arrangement FindBest()
        {
            Arrangement? best = null;
            foreach (var scale in HasPicture ? PictureScales : [1])
            {
                _pictureScale = scale;
                foreach (var arrange in Arrangements())
                {
                    var next = arrange();
                    next.IsPictureSmaller = scale < 1 && next.Picture is not null;
                    if (best is null || next.IsBetterThan(best)) best = next;
                    if (best.IsGood) return best;
                }
                if (best!.IsReadable) return best;
            }
            return best!;
        }

        private DrawnText Describe(LabelField field, DrawnWords words, Arrangement from)
        {
            var part = from.Parts[field];
            var shapes = part.Lines.Select(line => LabelFont.Shape(line.Text, line.Face)).OfType<ShapedText>().ToList();
            return new(words.Box, words.Size, words.Side, part.Face, part.Ink, part.Wanted is { } wanted && words.Size < wanted - 0.01,
                shapes.Any(shape => shape.IsMissing), shapes.Select(shape => shape.OtherFont).FirstOrDefault(font => font is not null));
        }

        // Inside the edge, so that a small shift in the printer doesn't show. The words and barcodes start further inside.
        private void AddBorder(Arrangement result)
        {
            var inside = Math.Min(1, _edge / 2);
            result.Items.Add(new OutlineItem(new(inside, inside, _width - 2 * inside, _height - 2 * inside), _sheet.Shape,
                Math.Max(0, _sheet.CornerRadius - inside), Math.Min(0.4, inside / 2)) { Colour = _look.BorderColour ?? LabelColours.Ink });
        }

        // Japanese has its own letters beside the Chinese characters, and Korean too. If there are none, Windows knows what
        // the user reads.
        private HanStyle GetHan()
        {
            foreach (var letter in _design.Fields.Where(field => !_words.IsEmpty(field)).SelectMany(field => _words[field]))
            {
                if (letter is >= '\u3041' and <= '\u30ff') return HanStyle.Japanese;
                if (letter is >= '\uac00' and <= '\ud7a3') return HanStyle.Korean;
            }
            return UsualHan.Value;
        }

        private static readonly Lazy<HanStyle> UsualHan = new(() =>
        {
            foreach (var language in GlobalizationPreferences.Languages)
            {
                if (language.StartsWith("ja", StringComparison.OrdinalIgnoreCase)) return HanStyle.Japanese;
                if (language.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) return HanStyle.Korean;
                if (!language.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) continue;
                return language.Contains("Hant", StringComparison.OrdinalIgnoreCase) || language.EndsWith("TW", StringComparison.OrdinalIgnoreCase)
                    || language.EndsWith("HK", StringComparison.OrdinalIgnoreCase) ? HanStyle.Traditional : HanStyle.Chinese;
            }
            return HanStyle.Chinese;
        });

        // ---- The designs. The first arrangement that is good is used. ----

        private Func<Arrangement>[] Arrangements() => _design.Kind switch
        {
            DesignKind.Address or DesignKind.ReturnAddress => [() => Address(Math.Max(_edge, _width * 0.1)), () => Address(_edge)],
            DesignKind.PriceTag => !HasCode ? [PriceTagWords]
                : !Has(LabelField.Price) || !Has(LabelField.ProductName) && !Has(LabelField.Details) ? [PriceTagStacked, PriceTagBeside]
                : IsRound || IsTall ? [PriceTagStacked, PriceTagRow, PriceTagCompact]
                : IsWide ? [PriceTagBeside, PriceTagRow, PriceTagCompact, PriceTagStacked]
                : [PriceTagRow, PriceTagBeside, PriceTagCompact, PriceTagStacked],
            // Without words for the panel, there is no panel.
            DesignKind.OfferTag => OfferWords().Count == 0 ? [OfferPlain]
                : !HasCode && !HasPicture && !Has(LabelField.ProductName) && !Has(LabelField.Details) ? [OfferWhole]
                : IsRound || IsTall ? [() => OfferTop(0.42), () => OfferTop(0.5)]
                : IsWide && HasCode && (Has(LabelField.ProductName) || Has(LabelField.Details)) ? [OfferWide, OfferLeft, () => OfferTop(0.42)]
                : [OfferLeft, () => OfferTop(0.42)],
            DesignKind.Barcode => !Has(LabelField.ProductName) ? [BarcodeBelow] : [BarcodeBelow, BarcodeBeside],
            DesignKind.QrCode => !HasCode ? [QrWords]
                : IsRound || IsTall || QrLines(1).Count == 0 ? [QrBelow, QrBeside] : [QrBeside, QrBelow],
            DesignKind.NameBadge => [NameBadge],
            DesignKind.FileLabel => [IsRound ? FileRound : FileLabel],
            DesignKind.RoundJar => [() => RoundJar(1), () => RoundJar(0.4)],
            _ => !Has(LabelField.BlankText) && !HasCode && _look.Picture is not null ? [OnlyPicture]
                : HasCode && !Has(LabelField.BlankText) ? [BlankBelow]
                : HasCode && IsWide ? [BlankBeside, BlankBelow] : HasCode ? [BlankBelow, BlankBeside] : [BlankWords],
        };

        private Arrangement Address(double left)
        {
            var result = new Arrangement();
            var side = IsRound ? TextSide.Centre : TextSide.Left;
            // With a picture there is less room, so it starts further left.
            if (HasPicture) left = Math.Max(_edge, left * 0.7);
            var region = IsRound ? _area : _area.With(left, _area.Box.Y, _area.Box.Right, _area.Box.Bottom);
            result.Add(LabelStack.Make(Main(result, region, side), side, AddressLines()));
            return result;
        }

        // The first line has a look of its own. While the user has not chosen a size, all lines have the same one.
        private List<StackPart> AddressLines()
        {
            const double size = 12.4;
            var lines = Lines(LabelField.Address);
            Color? colour = _design.Kind == DesignKind.ReturnAddress ? LabelColours.Company : null;
            var first = Text(LabelField.Address, size, isBold: true, colour: colour, lines: lines[..1], part: LabelField.AddressFirstLine)!;
            if (lines.Count == 1) return [first];
            var others = Text(LabelField.Address, size, lines: lines[1..])!;
            others.Above = first;
            return [first, others];
        }

        private TextPart? Name(double size = 13) => Text(LabelField.ProductName, size, isBold: true);

        private TextPart? Details(double gap = 1.1, double size = 9) => Text(LabelField.Details, size, gap, colour: LabelColours.Details);

        private TextPart? Price(double size, double gap = 0, Color? colour = null, Color? example = null, Color? on = null) =>
            Text(LabelField.Price, size, gap, isBold: true, colour: colour, example: example, prefersOneLine: true, on: on);

        private TextSide UsualSide => IsRound || IsTall ? TextSide.Centre : TextSide.Left;

        private Arrangement PriceTagWords()
        {
            var result = new Arrangement();
            var region = UsualSide == TextSide.Left ? _area.With(Math.Max(_edge, _width * 0.065), _area.Box.Y, _area.Box.Right, _area.Box.Bottom) : _area;
            result.Add(LabelStack.Make(Main(result, region, UsualSide), UsualSide, Shown(Name(15), Details(1.1, 10), Price(30, 2.6))));
            return result;
        }

        // The name on top, the barcode and the price side by side below it.
        private Arrangement PriceTagRow()
        {
            var result = new Arrangement();
            const double priceRoom = 10;
            var code = _code!.Value;
            var region = Main(result, Indented(), TextSide.Left);
            var row = result.Add(LabelStack.Make(region, TextSide.Left,
                [.. Shown(Name(), Details()), Space(code.Width + Between + priceRoom, code.Height, CodeHeight(0.45, region), 3)]));
            if (row.Count == 0) return result;

            var most = Math.Min(row[0].Width * 0.54, _codeKind == BarcodeKind.Qr ? row[0].Height : double.MaxValue);
            var width = Math.Max(code.Width, Math.Min(most, row[0].Width - Between - priceRoom));
            AddCode(result, row[0] with { Width = width });
            result.Add(LabelStack.Make(new(new(row[0].X + width + Between, row[0].Y, row[0].Width - width - Between, row[0].Height)),
                TextSide.Centre, Shown(Price(23))));
            return result;
        }

        // The words on the left, the barcode on the right.
        private Arrangement PriceTagBeside()
        {
            var result = new Arrangement();
            if (Beside(result) is { } words)
                result.Add(LabelStack.Make(words, TextSide.Left, Shown(Name(), Details(), Price(23, 2.2))));
            return result;
        }

        private Arrangement PriceTagStacked()
        {
            var result = new Arrangement();
            Below(result, Shown(Name(), Details(), Price(23, 2.2)), TextSide.Centre);
            return result;
        }

        // For small labels: the name and the price in one line.
        private Arrangement PriceTagCompact()
        {
            var result = new Arrangement();
            var line = SmallestLine(LabelField.ProductName, LabelField.Price);
            var code = _code!.Value;
            var region = Main(result, _area, TextSide.Left);
            var spaces = result.Add(LabelStack.Make(region, TextSide.Left,
                [Space(12, line, line * 2.2 * _factor), .. Shown(Details(0.4)), Space(code.Width, code.Height, CodeHeight(0.45, region), 1)]));
            if (spaces.Count == 0) return result;

            var top = spaces[0];
            var half = (top.Width - 1) * (Has(LabelField.ProductName) ? 0.6 : 0);
            result.Add(LabelStack.Make(new(top with { Width = half }), TextSide.Left, Shown(Name())));
            result.Add(LabelStack.Make(new(new(top.X + half + 1, top.Y, top.Width - half - 1, top.Height)), TextSide.Right, Shown(Price(15))));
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
            var words = Main(result, _area.With(left, _edge, right, _height - _edge), TextSide.Left);
            if (words.Box.Width < 10) return result.Fail();
            result.Add(LabelStack.Make(words, TextSide.Left, Shown(Name(), Details())));
            AddCode(result, new(right + Between, _edge, code, _area.Box.Height));
            return result;
        }

        // Only prices: the panel is the whole label.
        private Arrangement OfferWhole()
        {
            var result = new Arrangement();
            AddPanel(result, Whole, LabelColours.Offer);
            result.Add(LabelStack.Make(_area, TextSide.Centre, OfferWords()));
            return result;
        }

        // Nothing for the panel, so there is none.
        private Arrangement OfferPlain()
        {
            var result = new Arrangement();
            AddProduct(result, Indented(), UsualSide);
            return result;
        }

        private List<StackPart> OfferWords()
        {
            var before = $"{_words[LabelField.BeforeWord].Trim()} {Words(LabelField.OldPrice)}".Trim();
            var (colour, example, on) = (LabelColours.OnOffer, LabelColours.ExampleOnOffer, LabelColours.Offer);
            var price = Price(23, 4.2, LabelColours.OfferPrice, example, on);
            var words = Text(LabelField.OfferWord, 10, isBold: true, colour: colour, example: example, spacing: 0.13, on: on);
            // The word "Before" alone says nothing.
            var old = Text(LabelField.OldPrice, 9.7, 2.2, colour: colour, example: example, text: before, on: on);
            var parts = Shown(words, price, old);
            if (old is not null && price is not null)
                parts.Insert(parts.Count - 1, new RulePart { Gap = 3.4 * _factor, Colour = old.Colour, IsHidden = old.IsHidden });
            return parts;
        }

        // The name and details of an offer, with the barcode below them.
        private void AddProduct(Arrangement result, Region region, TextSide side)
        {
            if (HasCode) Below(result, Shown(Name(), Details()), side, region, 3.6);
            else result.Add(LabelStack.Make(Main(result, region, side), side, Shown(Name(14), Details(1.1, 10))));
        }

        private Arrangement BarcodeBelow()
        {
            var result = new Arrangement();
            if (HasCode) Below(result, Shown(Name(10.5)), TextSide.Centre, gap: 3, part: Has(LabelField.ProductName) ? 0.62 : 1);
            else result.Add(LabelStack.Make(Main(result, _area), TextSide.Centre, Shown(Name(20))));
            return result;
        }

        private Arrangement BarcodeBeside()
        {
            var result = new Arrangement();
            if (!HasCode) return BarcodeBelow();
            if (Beside(result) is { } words) result.Add(LabelStack.Make(words, TextSide.Left, Shown(Name(12))));
            return result;
        }

        private List<StackPart> QrLines(double scale) => Shown(
            Text(LabelField.QrLine1, 13.5 * scale, isBold: true),
            Text(LabelField.QrLine2, 8 * scale, 1.6, colour: LabelColours.Details),
            Text(LabelField.QrLine3, 8 * scale, 0.5, colour: LabelColours.Details));

        private Arrangement QrWords()
        {
            var result = new Arrangement();
            result.Add(LabelStack.Make(Main(result, _area), TextSide.Centre, QrLines(1.4)));
            return result;
        }

        private Arrangement QrBeside()
        {
            var result = new Arrangement();
            var area = Main(result, _area, TextSide.Left);
            var side = Math.Min(area.Box.Height, area.Box.Width * 0.55);
            var smallest = _code!.Value.Width;
            if (IsRound || side < smallest || area.Box.Width - side < 10) return result.Fail();

            AddCode(result, area.Box with { Width = side });
            result.Add(LabelStack.Make(area.With(area.Box.X + side, area.Box.Y, area.Box.Right, area.Box.Bottom), TextSide.Left, QrLines(1)));
            return result;
        }

        private Arrangement QrBelow()
        {
            var result = new Arrangement();
            var code = _code!.Value;
            var area = Main(result, _area);
            var lines = QrLines(1);
            var height = Math.Min(area.Box.Height * (lines.Count > 0 ? 0.6 : 1), area.Box.Width);
            var spaces = result.Add(LabelStack.Make(area, TextSide.Centre, [Space(code.Width, code.Height, height), .. lines]));
            if (spaces.Count > 0) AddCode(result, spaces[0]);
            return result;
        }

        private Arrangement NameBadge()
        {
            var result = new Arrangement();
            var smallestLine = SmallestLine(LabelField.BadgeHeading);
            // Without a heading it is only a stripe, and the name gets the room.
            var band = Has(LabelField.BadgeHeading)
                ? Math.Max(_height * (IsRound ? 0.3 : 0.235), _edge + smallestLine + 0.3)
                : _height * (IsRound ? 0.16 : 0.1);
            AddPanel(result, new(0, 0, _width, band), LabelColours.Band);

            // In the middle of the band if that is far enough from the edge of the label.
            var bottom = !IsRound && band - 2 * _edge >= smallestLine ? band - _edge : band - 0.3;
            var heading = Shown(Text(LabelField.BadgeHeading, 10, isBold: true, colour: LabelColours.OnBand,
                example: LabelColours.ExampleOnBand, spacing: 0.1, on: LabelColours.Band));
            if (heading.Count > 0) result.Add(LabelStack.Make(_area.With(_edge, _edge, _width - _edge, bottom), TextSide.Centre, heading));
            var below = Main(result, _area.With(_edge, band + (HasPicture ? 1.5 : 0.5), _width - _edge, _height - _edge));
            result.Add(LabelStack.Make(below, TextSide.Centre,
                Shown(Text(LabelField.BadgeName, 26, isBold: true), Text(LabelField.BadgeLine, 11, 1.2, colour: LabelColours.Details))));
            return result;
        }

        private List<StackPart> FileWords() => Shown(
            Text(LabelField.FileHeading, 9.6, isBold: true, colour: LabelColours.Heading, spacing: 0.1),
            Text(LabelField.FileTitle, 18, 1.4, isBold: true),
            Text(LabelField.FileLine, 11, 2));

        private Arrangement FileLabel()
        {
            var result = new Arrangement();
            var strip = Math.Clamp(_width * 0.08, Math.Min(3, _width * 0.1), 14);
            AddPanel(result, new(0, 0, strip, _height), LabelColours.Strip);
            var region = _area.With(strip + Math.Max(_edge, _width * 0.07), _edge, _width - _edge, _height - _edge);
            result.Add(LabelStack.Make(Main(result, region, TextSide.Left), TextSide.Left, FileWords()));
            return result;
        }

        // A strip on the left would leave too little room in a circle.
        private Arrangement FileRound()
        {
            var result = new Arrangement();
            var strip = _height * 0.16;
            AddPanel(result, new(0, 0, _width, strip), LabelColours.Strip);
            result.Add(LabelStack.Make(Main(result, _area.With(_edge, strip + 1, _width - _edge, _height - _edge)), TextSide.Centre, FileWords()));
            return result;
        }

        /// <param name="loose">Less for small labels: then the lines are nearer to the middle, where a circle has more room.</param>
        private Arrangement RoundJar(double loose)
        {
            var result = new Arrangement();
            // On a rectangular label, a circle in the middle.
            var radius = Math.Min(_width, _height) / 2 - Math.Min(2, _edge);
            var middle = new MmPoint(_width / 2, _height / 2);
            var ring = new MmRect(middle.X - radius, middle.Y - radius, 2 * radius, 2 * radius);
            // A coloured line needs to be a little thicker than a black one.
            var line = Math.Clamp((_look.PartColour is null ? 0.012 : 0.025) * radius, 0.2, 0.8);
            (result.Part, result.PartColour) = (ring, PartColour(LabelColours.Ink));
            result.Items.Add(new OutlineItem(ring, LabelShape.Round, 0, line) { Colour = result.PartColour });

            var inside = radius - Math.Min(1.5 + radius * 0.03, radius * 0.25);
            var region = new Region(new(middle.X - inside, middle.Y - inside, 2 * inside, 2 * inside), middle, inside);
            result.Add(LabelStack.Make(Main(result, region), TextSide.Centre, Shown(
                Text(LabelField.JarHeading, 8, colour: LabelColours.Heading, spacing: 0.1 * loose),
                Text(LabelField.JarName, loose < 1 ? 13 : 19, 2 * loose, isBold: true),
                Text(LabelField.JarLine, 8.5, 2.4 * loose, colour: LabelColours.Details))));
            return result;
        }

        private TextPart? BlankText(double size) => Text(LabelField.BlankText, size);

        private Arrangement BlankWords()
        {
            var result = new Arrangement();
            result.Add(LabelStack.Make(Main(result, _area), TextSide.Centre, Shown(BlankText(15))));
            return result;
        }

        private Arrangement BlankBelow()
        {
            var result = new Arrangement();
            Below(result, Shown(BlankText(13)), TextSide.Centre, part: Has(LabelField.BlankText) ? 0.45 : 0.8);
            return result;
        }

        private Arrangement BlankBeside()
        {
            var result = new Arrangement();
            if (Beside(result) is { } words) result.Add(LabelStack.Make(words, TextSide.Centre, Shown(BlankText(13))));
            return result;
        }

        // A blank label with nothing but a picture.
        private Arrangement OnlyPicture()
        {
            var result = new Arrangement();
            var part = _look.PictureSize switch { PictureSize.Small => 0.45, PictureSize.Medium => 0.7, _ => 1 };
            var ratio = (double)_look.Picture!.Width / _look.Picture.Height;
            var room = _area.Box;
            // In a circle the corners of the picture have to be on the circle.
            var height = IsRound ? 2 * _area.Radius / Math.Sqrt(1 + ratio * ratio) : Math.Min(room.Height, room.Width / ratio);
            height *= part;
            AddPicture(result, new((_width - height * ratio) / 2, (_height - height) / 2, height * ratio, height));
            return result;
        }

        // ---- The picture ----

        // The longer side of a picture. Smaller ones would only be a dot.
        private const double SmallestPicture = 4;

        private static readonly double[] PictureScales = [1, 0.8, 0.62, 0.48, 0.36, 0.26];

        /// <summary>Puts the picture into the main part of the label, if there is one.</summary>
        /// <param name="side">The side of the words, for a picture above them.</param>
        /// <returns>The room that is left for everything else.</returns>
        private Region Main(Arrangement result, Region region, TextSide side = TextSide.Centre)
        {
            if (!HasPicture || region.Box.Width <= 0 || region.Box.Height <= 0) return region;

            var ratio = _look.Picture is { } picture ? (double)picture.Width / picture.Height : 1;
            var box = region.Box;
            var gap = Math.Clamp(_width * 0.035, 0.5, 5);
            var index = (int)_look.PictureSize;
            // Only very small labels can't give this.
            var lowest = Math.Min(SmallestPicture, Math.Min(box.Width, box.Height) * 0.5) / Math.Max(1, ratio);
            if (_look.Place == PicturePlace.Top)
            {
                var height = box.Height * new[] { 0.24, 0.36, 0.5 }[index] * _pictureScale;
                height = Math.Max(height, lowest);
                // In a circle there is more room further down. It takes a smaller picture if the wanted one is too wide.
                var bottom = box.Y + (region.IsRound ? Math.Max(height, region.Radius * 0.45 * _pictureScale) : height);
                var (left, right) = region.Between(bottom - height, bottom);
                while (height * ratio > right - left && height > 0.1)
                {
                    height *= 0.95;
                    (left, right) = region.Between(bottom - height, bottom);
                }
                // A wide logo is low, and leaves more room.
                if (!region.IsRound) bottom = box.Y + height;
                var x = side == TextSide.Left ? left : (left + right - height * ratio) / 2;
                AddPicture(result, new(x, bottom - height, height * ratio, height));
                return region.With(box.X, Math.Min(box.Bottom, bottom + gap * 0.6), box.Right, box.Bottom);
            }
            else
            {
                var width = box.Width * new[] { 0.2, 0.3, 0.42 }[index] * _pictureScale;
                var height = Math.Min(box.Height * new[] { 0.6, 0.85, 1 }[index] * _pictureScale, width / ratio);
                height = Math.Max(height, lowest);
                width = height * ratio;
                var y = box.Y + (box.Height - height) / 2;
                var (left, right) = region.Between(y, y + height);
                while (width > right - left && height > 0.1)
                {
                    (width, height) = (width * 0.95, height * 0.95);
                    y = box.Y + (box.Height - height) / 2;
                    (left, right) = region.Between(y, y + height);
                }
                var isLeft = _look.Place == PicturePlace.Left;
                var x = isLeft ? left : right - width;
                AddPicture(result, new(x, y, width, height));
                return isLeft
                    ? region.With(Math.Min(box.Right, x + width + gap), box.Y, box.Right, box.Bottom)
                    : region.With(box.X, box.Y, Math.Max(box.X, x - gap), box.Bottom);
            }
        }

        private void AddPicture(Arrangement result, MmRect box)
        {
            result.Picture = box;
            if (_look.Picture is { } picture) result.Items.Add(new PictureItem(picture, box));
            else if (_view != LabelView.Print) result.Items.AddRange(PictureMark.Make(box, _view == LabelView.Sample ? LabelColours.Company : LabelColours.Placeholder));
        }

        // ---- Parts of the arrangements ----

        /// <summary>The field is on the label.</summary>
        private bool Has(LabelField field) => _hasExamples || !_words.IsEmpty(field);

        private double SmallestLine(params LabelField[] fields) => fields.Where(Has).Select(field => Text(field, 1)!.Height)
            .Select(height => LabelFont.Millimetres(LabelStack.SmallestText) * (height.Ascent + height.Descent) + 0.01).DefaultIfEmpty(1).Max();

        /// <summary>
        /// The texts that are on the label. If some of the design are not, the others get a little larger: LabelStack makes
        /// them smaller again if there is no room.
        /// </summary>
        private static List<StackPart> Shown(params TextPart?[] parts)
        {
            var shown = parts.OfType<TextPart>().ToList();
            if (shown.Count == 0 || shown.Count == parts.Length) return [.. shown];

            var larger = 1 + 0.35 * (parts.Length - shown.Count) / parts.Length;
            foreach (var part in shown) part.Size = Math.Min(part.Size * larger, LargestTitle);
            return [.. shown];
        }

        // A little more room on the left, but not if a barcode needs it.
        private Region Indented()
        {
            var left = Math.Max(_edge, _width * 0.045);
            return _area.With(left, _area.Box.Y, _area.Box.Right, _area.Box.Bottom);
        }

        /// <summary>Words with the barcode below them.</summary>
        /// <param name="part">How much of the height the barcode should have.</param>
        private void Below(Arrangement result, List<StackPart> words, TextSide side, Region? region = null, double gap = 2.5, double part = 0.45)
        {
            var code = _code!.Value;
            region = Main(result, region ?? _area, side);
            var spaces = result.Add(LabelStack.Make(region, side,
                [.. words, Space(code.Width, code.Height, CodeHeight(part, region), gap)]));
            if (spaces.Count > 0) AddCode(result, spaces[0]);
        }

        /// <summary>The barcode on the right.</summary>
        /// <returns>The room for the words. Null if there is not enough.</returns>
        private Region? Beside(Arrangement result)
        {
            var code = _code!.Value;
            var area = Main(result, Indented(), TextSide.Left);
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

        private void AddPanel(Arrangement result, MmRect box, Color usual)
        {
            (result.Part, result.PartColour) = (box, PartColour(usual));
            result.Items.Add(LabelPanel.Make(Whole, _sheet.Shape, _sheet.CornerRadius, box, result.PartColour));
        }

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

        // Tabs and other signs without a picture look different in every output, or like a box.
        private static string Clean(string text) => string.Concat(text
            .Where(letter => letter is not ('\u00ad' or '\ufe0e' or '\ufe0f' or '\ufeff'))
            .Select(letter => char.IsControl(letter) || letter is '\u2028' or '\u2029' ? ' ' : letter)).Trim();

        /// <summary>The lines of a field where the user can type several.</summary>
        private List<string> Lines(LabelField field)
        {
            var typed = _words.IsEmpty(field) ? Messages.Example(field, _design.Kind, _codeKind) : _words[field];
            List<string> lines = [.. typed.ReplaceLineEndings("\n").Split('\n').Select(Clean)];
            while (lines.Count > 1 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
            while (lines.Count > 1 && lines[0].Length == 0) lines.RemoveAt(0);
            if (field == LabelField.Address && lines.Any(line => line.Length > 0)) lines.RemoveAll(line => line.Length == 0);
            return lines;
        }

        /// <param name="example">The colour of an example in the preview.</param>
        /// <param name="lines">Only these lines of the field.</param>
        /// <param name="part">Whose look it has. Null for the look of the field.</param>
        /// <param name="on">The usual colour of the panel that it stands on. Null for white paper.</param>
        /// <returns>Null if it is not on the label.</returns>
        private TextPart? Text(
            LabelField field, double size, double gap = 0, bool isBold = false, Color? colour = null, Color? example = null, double spacing = 0,
            bool prefersOneLine = false, string? text = null, Color? on = null, List<string>? lines = null, LabelField? part = null)
        {
            if (!Has(field)) return null;

            var isExample = _words.IsEmpty(field);
            lines ??= LabelDesign.HasLines(field) ? Lines(field) : [text ?? Words(field)];

            var look = _look[part ?? field];
            var ink = look.Colour ?? colour ?? LabelColours.Ink;
            // On a panel with another colour the words stay readable, unless the user has chosen their colour.
            var isOnOther = on is not null && _look.PartColour is not null && _look.PartColour != on;
            if (isOnOther && look.Colour is null) ink = LabelColours.ReadableOn(_look.PartColour!.Value);
            var colourOnPaper = ink;
            var isPale = isExample && _view == LabelView.Preview;
            if (isPale)
            {
                ink = look.Colour is not null || isOnOther
                    ? LabelColours.Between(ink, on is null ? LabelColours.Paper : PartColour(on.Value))
                    : example ?? LabelColours.Example;
            }

            var face = new LabelFace(look.Font, look.IsBold ?? isBold, look.IsItalic ?? false, _han);
            return new()
            {
                Field = part ?? field,
                Face = face,
                Lines = [.. lines.Select(line => new TextLine(line, LabelFont.For(line, face)))],
                Size = Math.Min(size * _factor, size >= 13 ? LargestTitle : LargestText),
                Wanted = look.Size,
                Side = look.Side,
                Gap = gap * _factor,
                Colour = ink,
                Ink = colourOnPaper,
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
            public Dictionary<LabelField, DrawnWords> Words { get; } = [];
            public Dictionary<LabelField, TextPart> Parts { get; } = [];
            public MmRect? Part { get; set; }
            public Color PartColour { get; set; }
            public MmRect? Picture { get; set; }
            public bool IsPictureSmaller { get; set; }
            public bool HasCode { get; set; }
            private bool IsWrong { get; set; }
            private double Smallest { get; set; } = 1;

            // The same for the sizes that the user has chosen.
            private double Chosen { get; set; } = 1;

            public bool IsGood => !IsWrong && TooLong.Count == 0 && Smallest >= GoodText && Chosen > 0.999;

            /// <summary>Good enough not to make the picture smaller.</summary>
            public bool IsReadable => !IsWrong && TooLong.Count == 0 && Smallest > 0.5;

            /// <returns>The places of the SpaceParts, none if they don't fit.</returns>
            public List<MmRect> Add(StackResult stack)
            {
                Items.AddRange(stack.Items);
                TooLong.UnionWith(stack.TooLong);
                foreach (var (field, words) in stack.Words) (Words[field], Parts[field]) = (words, stack.Parts[field]);
                Smallest = Math.Min(Smallest, stack.Smallest);
                Chosen = Math.Min(Chosen, stack.Chosen);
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
                // A larger chosen size, but not for words that are hard to read.
                if (IsReadable != other.IsReadable) return IsReadable;
                return Math.Abs(Chosen - other.Chosen) > 0.001 ? Chosen > other.Chosen : Smallest > other.Smallest;
            }
        }
    }
}
