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

## For the rating card
- `FinishedJobs.Count` has the number of finished prints and PDFs. Nothing shows it yet.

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
- **Not tested in M4:** a real printer (also its margins, and the message about parts that it can't reach), a PC without a printer, a print that fails, a full disk, high contrast, large text in Windows, other screen scales, a real screen reader.
- **Own sizes with very many labels:** with 2,000 tiny labels the window stands still for about 8 seconds each time the preview changes.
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
- **Wrong paper:** the warning in the print window doesn't stop the user from printing. It has to be seen with real printers too: some may report their paper sizes differently.
- **Edge of the paper:** many printers can't reach the outer 4 to 6 mm. The outer labels start at 4.76 mm on the Letter sheet and at 4.65 mm on the A4 sheet of 8, so a line at their edge can be cut off. The app says it after printing only if words, a barcode or a picture are there, and only as well as the printer reports its margins.
- **Scaling by the printer driver:** "fit to page" in the driver's own settings is not visible to the app. The 100 mm line on a test page shows it.
- **Thin barcodes** were read by software, not by a real scanner from paper. Label printers with 203 dpi are not tested.
- **Large Excel files** are read into memory as a whole. There is no limit and no Cancel yet.
- **ClosedXML and what it brings in** also have to be checked for security problems before each release.
