namespace LabelMakerPro
{
    /// <summary>What the user has typed, for all designs. It lives until the user starts a new label, opens a saved one or closes the app.</summary>
    public sealed class LabelWords
    {
        private readonly Dictionary<LabelField, string> _texts = [];

        /// <summary>The type of the barcode. The QR code label doesn't use it.</summary>
        public BarcodeKind BarcodeKind { get; set; }

        /// <summary>Exactly as typed.</summary>
        public string this[LabelField field]
        {
            get => _texts.GetValueOrDefault(field) ?? Messages.FirstWords(field);
            set => _texts[field] = value;
        }

        public bool IsEmpty(LabelField field) => string.IsNullOrWhiteSpace(this[field]);

        /// <summary>The user has typed something in one of the fields of this design. Words that were there at the start don't count.</summary>
        public bool IsFilledIn(LabelDesign design) => design.Fields.Any(IsTyped);

        /// <summary>Something would be lost.</summary>
        public bool IsAnythingTyped => _texts.Keys.Any(IsTyped);

        public BarcodeKind KindIn(LabelDesign design) => design.CodeField == LabelField.QrText ? BarcodeKind.Qr : BarcodeKind;

        public void Clear()
        {
            _texts.Clear();
            BarcodeKind = default;
        }

        /// <summary>The user has typed it. Words that were there at the start don't count.</summary>
        public bool IsTyped(LabelField field) => !IsEmpty(field) && this[field] != Messages.FirstWords(field);
    }
}
