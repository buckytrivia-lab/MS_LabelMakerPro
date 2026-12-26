# Future

## Ideas
- Label-roll printers.
- Moving items freely on the label.
- Automatic numbering.
- More designs.
- For Arabic and Hebrew, also mirror the places of the barcode, the price and the panels.
- Searchable text in the PDF for the languages that are drawn as outlines.
- A backup file with all saved labels and their pictures, to save and to read in again. See the risk about lost labels.
- Folders for labels.
- Excel lists: pictures from the list, several lists on one label, changing cells in the app, choosing the sheet of the file, a column for the number of copies.
- A way to look at damaged label files, or to delete them. Until they are gone, no old picture copy is deleted.

## For the packaging milestone
- Store identity and publisher values in Package.appxmanifest.
- Try "Rate this app" and "Send feedback" in the copy from the Store. Before that only their messages can be tested.
- The template asks for the capability `systemAIModels`. The app doesn't use it: take it out.
- Own icons instead of the template's. The app mark in the title bar is drawn in MainWindow.xaml.
- Check `Assets\Notices.txt` against what is really in the package. The AI and ML parts of the Windows App SDK are in the build output but are not used: leave them out as in PDFMergeSplit, or add their notices.

## Known risks
- **Not tested in M2:** high contrast themes, large text in Windows, other screen scales than 100 %, two screens, a real screen reader, and the first start in the US or Canada.
- **Sheets differ between makers** by a few tenths of a millimetre. See the 30 labels on US Letter in NOTES.md.
- **Not tested in M3A:** a real printer, a real scanner, high contrast, large text in Windows, other screen scales, a real screen reader.
- **Not tested in M3B:** a real printer, a real drag and drop, high contrast, large text in Windows, other screen scales, a real screen reader. Nobody who reads Hindi, Telugu, Chinese, Japanese or Arabic has checked the labels.
- **Not tested in M4:** a real printer (also its margins, and the message about parts that it can't reach), a PC without a printer, a print that fails, a full disk, high contrast, large text in Windows, other screen scales, a real screen reader.
- **Not tested in M5B:** a real printer with the size correction, a printer whose driver shrinks the page by itself, high contrast, large text in Windows, other screen scales, a real screen reader.
- **The size correction can't check the page:** if the user measures an old test page, printed with another correction, the result is wrong. The words in the dialog and on the page are the only help.
- **One size correction for all printers:** who prints at home and in a shop has to turn it off and on.
- **Printers that shrink the page to one side** and not to its middle: the size is right then, but the user has to move the labels too.
- **Own sizes with very many labels:** with 2,000 tiny labels the window stands still for about 8 seconds each time the preview changes.
- **Language fonts can be missing:** some come with Windows only for its languages. Then the message about missing letters is shown.
- **Chinese characters** look a little different in Japanese and Chinese. The app chooses by the other letters and the languages of Windows, which can be wrong for a text of only such characters.
- **Saved labels are lost** when the app is uninstalled or the PC is changed: they are in the app's own folder. There is no backup yet.
- **Shutting down Windows** may close the app without the question about unsaved work.
- **Two windows of the app** with the same saved label: the last one that saves wins.
- **Not tested in M5:** the real window of the Store, a real email app, a print to a real printer before the rating card, a full disk, high contrast, large text in Windows, other screen scales, a real screen reader.
- **Not tested in M6:** lists saved by a real Excel (the test files were made with ClosedXML), a real drag and drop, a click on Cancel while a PDF of a list is made (it is ready too soon; tested in code only), a real printer, high contrast, large text in Windows, other screen scales, a real screen reader.
- **An older app and labels with a list:** it doesn't show them, because their file has version 2. It says how many labels are not shown.
- **Colour panels go up to the edge of the label.** If the printer shifts the page, a white line or a coloured edge on the next label can show.
- **Unsaved own size:** closing the app while the boxes are open loses what is typed there. There is no question about it yet.
- **Label text in the crash log:** the message of an error is logged after a filter. The filter removes text in quotes, paths and file names, but can't recognize other label text. Errors from reading Excel files are logged without their message.
- **PDFsharp stays at 6.2.4**, so it gets no fixes from later versions.
- **Exact package versions** don't update by themselves. Look for security fixes before each release.
- **Trimming and AOT are off**, so the package is larger.
- **Only x64 is tested.** x86 and ARM64 are in the project but never built.
- **Printers differ** in margins and scaling, so labels can be printed a little out of place. Only one print shop was tried, with a test page and a sheet of real labels: see NOTES.md.
- **Wrong paper:** the warning in the print window doesn't stop the user from printing. It has to be seen with real printers too: some may report their paper sizes differently.
- **Edge of the paper:** many printers can't reach the outer 4 to 6 mm. The outer labels start at 4.76 mm on the Letter sheet and at 4.65 mm on the A4 sheet of 8, so a line at their edge can be cut off. The Print step says it before if something coloured is there. After printing the app says it only if words, a barcode or a picture are there, and only as well as the printer reports its margins.
- **Scaling by the printer driver:** "fit to page" in the driver's own settings is not visible to the app. The reminder before printing warns about it, the 100 mm line on a test page shows it, and the size correction helps if the printer has no other setting.
- **Thin barcodes** were read by software, not by a real scanner from paper. Label printers with 203 dpi are not tested.
- **Large Excel files** of up to 20 MB (100 MB unpacked) are read into memory as a whole. An 11 MB file took 4.5 seconds and up to about 540 MB.
- **ClosedXML and what it brings in** also have to be checked for security problems before each release.
