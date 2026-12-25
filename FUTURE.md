# Future

## Ideas
- Label-roll printers.
- Moving items freely on the label.
- Automatic numbering.
- More designs.
- For Arabic and Hebrew, also mirror the places of the barcode, the price and the panels.
- Searchable text in the PDF for the languages that are drawn as outlines.

## For the milestone with Save label
- `LabelImage.RemoveOld` deletes every picture copy that is not in use at the start. Saved labels need their pictures: keep those.

## Must be gone before the Store package
- The line "This step is built in M4" in the Print step: `Messages.NotBuiltYet` and `NotBuiltText` in MainPage.xaml.

## For the packaging milestone
- Store identity and publisher values in Package.appxmanifest.
- The template asks for the capability `systemAIModels`. The app doesn't use it: take it out.
- Own icons instead of the template's. The app mark in the title bar is drawn in MainWindow.xaml.
- Check `Assets\Notices.txt` against what is really in the package. The AI and ML parts of the Windows App SDK are in the build output but are not used: leave them out as in PDFMergeSplit, or add their notices.

## Known risks
- **Not tested in M2:** high contrast themes, large text in Windows, other screen scales than 100 %, two screens, a real screen reader, and the first start in the US or Canada.
- **Sheets differ between makers** by a few tenths of a millimetre. See the 30 labels on US Letter in NOTES.md.
- **Not tested in M3A:** a real printer, a real scanner, high contrast, large text in Windows, other screen scales, a real screen reader.
- **Not tested in M3B:** a real printer, a real drag and drop, high contrast, large text in Windows, other screen scales, a real screen reader. Nobody who reads Hindi, Telugu, Chinese, Japanese or Arabic has checked the labels.
- **Language fonts can be missing:** some come with Windows only for its languages. Then the message about missing letters is shown.
- **Chinese characters** look a little different in Japanese and Chinese. The app chooses by the other letters and the languages of Windows, which can be wrong for a text of only such characters.
- **Closing the app loses the typed words, looks and pictures** without a question. Save label comes later.
- **Colour panels go up to the edge of the label.** If the printer shifts the page, a white line or a coloured edge on the next label can show.
- **Unsaved own size:** closing the app while the boxes are open loses what is typed there. There is no question about it yet.
- **Label text in the crash log:** the message of an error is logged after a filter. The filter removes text in quotes, paths and file names, but can't recognize other label text. Errors from reading Excel files are logged without their message.
- **PDFsharp stays at 6.2.4**, so it gets no fixes from later versions.
- **Exact package versions** don't update by themselves. Look for security fixes before each release.
- **Trimming and AOT are off**, so the package is larger.
- **Only x64 is tested.** x86 and ARM64 are in the project but never built.
- **Printers differ** in margins and scaling, so labels can be printed a little out of place. Real printing has to be tested by the user.
- **Wrong paper:** the user can turn off the paper size of the app in the print window, or choose another one. The app learns the paper size when it is asked for pages, so the Print screen has to warn.
- **Edge of the paper:** many printers can't reach the outer 4 to 6 mm. The outer labels start at 4.76 mm on the Letter sheet and at 4.65 mm on the A4 sheet of 8, so a line at their edge can be cut off. Compare with `PrintOutcome.Printable`.
- **Scaling by the printer driver:** "fit to page" in the driver's own settings is not visible to the app. The 100 mm line on a test page shows it.
- **Thin barcodes** were read by software, not by a real scanner from paper. Label printers with 203 dpi are not tested.
- **Large Excel files** are read into memory as a whole. There is no limit and no Cancel yet.
- **ClosedXML and what it brings in** also have to be checked for security problems before each release.
