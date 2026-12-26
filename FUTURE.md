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

## After the first upload
- Try "Rate this app" and "Send feedback" in the copy from the Store. Before that only their messages can be tested.
- If the code changes before the upload, build the package again and run the certification kit again (NOTES.md, "Store packaging").

## Not tested yet
Everything else is in the test list in NOTES.md. High contrast, large text, screen scales of 125 and 150 %, names for screen readers, spoken messages and the first start in the US were tested in M7.
- A real printer: its margins, the message about parts that it can't reach, the size correction, a driver that shrinks the page by itself, a print that fails, and the rating card after a real print. Until now there were only two print shops, with PDFs.
- A real scanner, reading from paper.
- A PC without a printer, and a full disk.
- Two screens with different scales.
- Narrator itself. The names, roles and messages that it gets were read with UI Automation.
- A real drag and drop. The code behind it was tested.
- A list saved by Excel itself. The test files are from ClosedXML. A list saved by Google Sheets as .xlsx was opened by hand and works: 8 of 8 rows.
- Cancel while a PDF of a list is made: it is ready too soon. Tested in code only.
- The real rating window of the Store, and a real email app.
- Hindi, Telugu, Chinese, Japanese and Arabic labels, looked at by somebody who reads them.
- x86 and ARM64. They are in the project but were never built.

## Known risks
- **Sheets differ between makers** by a few tenths of a millimetre. See the 30 labels on US Letter in NOTES.md.
- **The size correction can't check the page:** if the user measures an old test page, printed with another correction, the result is wrong. The words in the dialog and on the page are the only help.
- **One size correction for all printers:** who prints at home and in a shop has to turn it off and on.
- **The size correction is not proven on paper.** It is for printers that only offer "Fit to page". The only try ("Evening 3", 3.1 % larger) was on a printer that does not make pages smaller, so the labels came out too large. A correction for one printer is wrong on another.
- **Printers that shrink the page to one side** and not to its middle: the size is right then, but the user has to move the labels too.
- **Language fonts can be missing:** some come with Windows only for its languages. Then the message about missing letters is shown.
- **Chinese characters** look a little different in Japanese and Chinese. The app chooses by the other letters and the languages of Windows, which can be wrong for a text of only such characters.
- **Saved labels are lost** when the app is uninstalled or the PC is changed: they are in the app's own folder. There is no backup yet.
- **Shutting down Windows** may close the app without the question about unsaved work.
- **Two windows of the app** with the same saved label: the last one that saves wins.
- **An older app and labels with a list:** it doesn't show them, because their file has version 2. It says how many labels are not shown.
- **Colour panels go up to the edge of the label.** If the printer shifts the page, a white line or a coloured edge on the next label can show.
- **Unsaved own size:** closing the app while the boxes are open loses what is typed there. A question about it would be a new dialog, so it was left in M7.
- **PDFsharp stays at 6.2.4**, so it gets no fixes from later versions.
- **Exact package versions** don't update by themselves. Look for security fixes before each release.
- **Trimming and AOT are off**, so the package is larger.
- **Printers differ** in margins and scaling, so labels can be printed a little out of place. On a real sheet of 8 they were about 1 mm too high and 0.5 mm too far left with Custom 100 ("Evening 4"): that is the paper feed. Only print shops were tried: see NOTES.md.
- **Wrong paper:** the warning in the print window doesn't stop the user from printing. It has to be seen with real printers too: some may report their paper sizes differently.
- **Edge of the paper:** many printers can't reach the outer 4 to 6 mm. The outer labels start at 4.76 mm on the Letter sheet and at 4.65 mm on the A4 sheet of 8, so a line at their edge can be cut off. The Print step says it before if something coloured is there. After printing the app says it only if words, a barcode or a picture are there, and only as well as the printer reports its margins.
- **Scaling by the printer driver:** "fit to page" in the driver's own settings is not visible to the app. The reminder before printing warns about it, the 100 mm line on a test page shows it, and the size correction helps if the printer has no other setting.
- **Thin barcodes** were read by software, not by a real scanner from paper. Label printers with 203 dpi are not tested.
- **Large Excel files** of up to 20 MB (100 MB unpacked) are read into memory as a whole. An 11 MB file took 4.5 seconds and up to about 540 MB.
- **ClosedXML and what it brings in** also have to be checked for security problems before each release.
