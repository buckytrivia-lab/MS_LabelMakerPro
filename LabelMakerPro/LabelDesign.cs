namespace LabelMakerPro
{
    public enum DesignKind
    {
        Address,
        ReturnAddress,
        PriceTag,
        OfferTag,
        Barcode,
        QrCode,
        NameBadge,
        FileLabel,
        RoundJar,
        Blank,
    }

    /// <summary>The filter buttons of the Design step.</summary>
    public enum DesignGroup
    {
        All,
        Address,
        PriceTags,
        BarcodeAndQr,
        NamesAndFiles,
        Round,
        Blank,
    }

    /// <summary>
    /// What the user can type. Two designs that have the same field share its words, so they stay when the user changes
    /// the design.
    /// </summary>
    public enum LabelField
    {
        Address,

        /// <summary>Only for the look: the first line of the address. The other lines have the look of Address.</summary>
        AddressFirstLine,
        ProductName,
        Details,

        /// <summary>The price of a price tag and the new price of an offer.</summary>
        Price,
        OldPrice,
        OfferWord,
        BeforeWord,

        /// <summary>The number, with the type of the barcode above it.</summary>
        Barcode,
        QrText,
        QrLine1,
        QrLine2,
        QrLine3,
        BadgeHeading,
        BadgeName,
        BadgeLine,
        FileHeading,
        FileTitle,
        FileLine,
        JarHeading,
        JarName,
        JarLine,
        BlankText,
    }

    /// <summary>One of the designs. How it is drawn is in <see cref="LabelLayout"/>, its words are in Messages.</summary>
    /// <param name="Fields">In the order of the Edit step.</param>
    public sealed record LabelDesign(DesignKind Kind, DesignGroup Group, params LabelField[] Fields)
    {
        /// <summary>In the order of the Design step.</summary>
        public static IReadOnlyList<LabelDesign> All { get; } = new List<LabelDesign>
        {
            new(DesignKind.Address, DesignGroup.Address, LabelField.Address),
            new(DesignKind.ReturnAddress, DesignGroup.Address, LabelField.Address),
            new(DesignKind.PriceTag, DesignGroup.PriceTags,
                LabelField.ProductName, LabelField.Details, LabelField.Price, LabelField.Barcode),
            new(DesignKind.OfferTag, DesignGroup.PriceTags,
                LabelField.ProductName, LabelField.Details, LabelField.OldPrice, LabelField.Price, LabelField.Barcode,
                LabelField.OfferWord, LabelField.BeforeWord),
            new(DesignKind.Barcode, DesignGroup.BarcodeAndQr, LabelField.ProductName, LabelField.Barcode),
            new(DesignKind.QrCode, DesignGroup.BarcodeAndQr,
                LabelField.QrText, LabelField.QrLine1, LabelField.QrLine2, LabelField.QrLine3),
            new(DesignKind.NameBadge, DesignGroup.NamesAndFiles, LabelField.BadgeHeading, LabelField.BadgeName, LabelField.BadgeLine),
            new(DesignKind.FileLabel, DesignGroup.NamesAndFiles, LabelField.FileHeading, LabelField.FileTitle, LabelField.FileLine),
            new(DesignKind.RoundJar, DesignGroup.Round, LabelField.JarHeading, LabelField.JarName, LabelField.JarLine),
            new(DesignKind.Blank, DesignGroup.Blank, LabelField.BlankText, LabelField.Barcode),
        };

        public string Name => Messages.DesignName(Kind);

        /// <summary>What can have a look of its own.</summary>
        public IEnumerable<LabelField> LookParts => Fields.SelectMany(PartsOf);

        /// <summary>The parts of the label where the words of a field are. Nearly always the field itself.</summary>
        public static LabelField[] PartsOf(LabelField field) =>
            field == LabelField.Address ? [LabelField.AddressFirstLine, LabelField.Address] : [field];

        /// <summary>The field with the text of the barcode or QR code. Null if the design has none.</summary>
        public LabelField? CodeField =>
            Fields.Contains(LabelField.Barcode) ? LabelField.Barcode : Fields.Contains(LabelField.QrText) ? LabelField.QrText : null;

        /// <summary>It has a barcode whose type the user can choose.</summary>
        public bool HasBarcodeKind => CodeField == LabelField.Barcode;

        /// <summary>The offer panel, the band, the strip or the ring. The user can change its colour.</summary>
        public bool HasColouredPart => Kind is DesignKind.OfferTag or DesignKind.NameBadge or DesignKind.FileLabel or DesignKind.RoundJar;

        /// <summary>There is a place for a picture, also while the user has none.</summary>
        public bool HasPicturePlace => Kind == DesignKind.ReturnAddress;

        /// <summary>Its box has several lines.</summary>
        public static bool HasLines(LabelField field) => field is LabelField.Address or LabelField.BlankText;
    }
}
