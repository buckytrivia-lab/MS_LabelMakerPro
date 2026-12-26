using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace LabelMakerPro
{
    /// <summary>A column of the table, for one place on the label.</summary>
    /// <param name="Index">Which cell of a row. -1 if no column of the list is chosen.</param>
    /// <param name="Typed">The words that are the same on all labels. Empty if there are none.</param>
    /// <param name="Width">In units of the screen.</param>
    public sealed record TableColumn(ListSlot Slot, int Index, string Typed, bool IsBarcode, double Width);

    /// <summary>A row of the table: its tick, its values and what is wrong with it. The table uses it again for other rows.</summary>
    public sealed partial class ListRowView : UserControl
    {
        private readonly List<TextBlock> _blocks = [];
        private IReadOnlyList<TableColumn> _columns = [];
        private SelectorItem? _container;
        private ListRow? _row;

        public ListRowView() => InitializeComponent();

        /// <summary>The user has clicked the tick of this row.</summary>
        public event EventHandler<ListRow>? TickAsked;

        public void Show(ListRow row, IReadOnlyList<TableColumn> columns, SelectorItem container)
        {
            if (row != _row)
            {
                Clear();
                _row = row;
                row.PropertyChanged += OnRowChanged;
            }
            _container = container;
            if (!ReferenceEquals(columns, _columns)) UseColumns(columns);
            Fill();
        }

        /// <summary>The row is not on the screen any more.</summary>
        public void Clear()
        {
            if (_row is not null) _row.PropertyChanged -= OnRowChanged;
            _row = null;
        }

        /// <summary>The table has other columns, or other widths.</summary>
        public void Change(IReadOnlyList<TableColumn> columns)
        {
            UseColumns(columns);
            if (_row is not null) Fill();
        }

        private void UseColumns(IReadOnlyList<TableColumn> columns)
        {
            _columns = columns;
            while (_blocks.Count < columns.Count)
            {
                Cells.ColumnDefinitions.Add(new());
                var block = new TextBlock { Margin = new(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
                block.IsTextTrimmedChanged += (_, _) => ToolTipService.SetToolTip(block, block.IsTextTrimmed ? block.Text : null);
                Grid.SetColumn(block, Cells.ColumnDefinitions.Count - 1);
                Cells.Children.Add(block);
                _blocks.Add(block);
            }
            for (var index = 0; index < _blocks.Count; index++)
                Cells.ColumnDefinitions[index + 1].Width = new(index < columns.Count ? columns[index].Width : 0);
            ReasonPart.MaxWidth = Math.Max(100, columns.Sum(column => column.Width) - 12);
        }

        private void OnRowChanged(object? sender, PropertyChangedEventArgs e) => Fill();

        private void Fill()
        {
            var row = _row!;
            var check = row.Check;
            var hasProblem = check.Problem != RowProblem.None;
            for (var index = 0; index < _blocks.Count; index++)
            {
                var block = _blocks[index];
                if (index >= _columns.Count)
                {
                    block.Text = "";
                    continue;
                }
                var column = _columns[index];
                var (text, isOwn) = TextOf(row, column);
                block.Text = text;
                var style = hasProblem && check.Field == column.Slot.Field && isOwn ? "WrongCellStyle" : !isOwn ? "QuietCellStyle" : index == 0 ? "FirstCellStyle" : "CellStyle";
                var wanted = (Style)Application.Current.Resources[style];
                if (!ReferenceEquals(block.Style, wanted)) block.Style = wanted;
            }

            Tick.IsChecked = row.IsTicked;
            Tick.IsEnabled = !check.IsBlocked;
            WarningFill.Visibility = ReasonPart.Visibility = hasProblem ? Visibility.Visible : Visibility.Collapsed;
            ReasonText.Text = check.Text;
            if (_container is not null)
                AutomationProperties.SetName(_container, Messages.RowForReader(row.IsTicked, _columns.Select(column => TextOf(row, column).Text), check.Text));
        }

        private static (string Text, bool IsOwn) TextOf(ListRow row, TableColumn column)
        {
            if (column.Index < 0) return (column.Typed, false);
            var cell = row.Cells[column.Index];
            return cell.IsError ? (Messages.ErrorInExcel, true)
                : cell.IsBlank ? (column.IsBarcode ? Messages.NoBarcode : "", false)
                : (Messages.OneLine(cell.Text), true);
        }

        private void OnTick(object sender, RoutedEventArgs e)
        {
            if (_row is { } row) TickAsked?.Invoke(this, row);
        }
    }
}
