# Label Maker Pro – rules for Claude Code

Read this at the start of every session. Technical facts and test rules are in NOTES.md; ideas and risks are in FUTURE.md.

## Project and git
- The project name and folder are fixed. Never rename the project, solution, folders or the namespace LabelMakerPro. The user sees the name "Label Maker Pro".
- WinUI 3, C#, .NET 10, packaged MSIX, x64 first.
- Trimming and AOT stay off in every configuration and publish profile. Trimming crashed earlier apps in Release when lists were filled.
- Package versions are exact, never "*". Change one only when the user agrees.
- One branch per milestone. Never merge or push unless the user says so.

## Store package
- The identity in Package.appxmanifest is that of the Store (NOTES.md, "Store packaging"). Never change it. Tests use a copy with an identity of its own.
- Release x64 only, AppxBundle Never, not signed: the Store signs. Never make or install a certificate. `AppPackages` stays out of git.
- The only capability is `runFullTrust`.
- After every new build for the Store, the certification kit runs again. Only the user clicks Yes on the administrator prompt.
- The csproj leaves out the parts of PDFsharp and the Windows App SDK that the app does not use (fonts, AI). When a library or its version changes, check what is in the package and update `Assets\Notices.txt`.

## Libraries
- PDFsharp 6.2.4 (never upgrade), for PDFs
- ZXing.Net 0.16.11, for barcode patterns
- ClosedXML 0.105.1, for Excel lists
- System.Security.Cryptography.Pkcs 10.0.16, only because PDFsharp asks for a version with security problems

## App
- Four steps: Design, Sheet, Edit, Print.
- Side menu: New label, My labels, Rate this app, Settings.
- All label positions and sizes are stored in millimetres.
- Label sheets are in `SheetLists.cs`. Never change an `Id` there, and change a measurement only when the user agrees. No label brand names, also not in comments or docs.
- Settings and own sizes go through `AppSettings.Change`, never to another file.
- Saved labels are `LabelFile`s, read and written only by `LabelStore`. What is new on a label must also go into `LabelFile`, and older files must still open. Never delete a damaged file.
- Ask with `MayLeaveAsync` before anything takes away the label in the steps.
- The pictures of sheets on the screen come from `SheetPicture`. Paper and labels are white in every theme.
- Describe every page once as a `PageDrawing`. `PdfPages` makes the PDF from it, `XamlPage` the printed page and the preview (`LabelPicture`).
- What is on a label comes only from `LabelLayout`, for the preview, the printed page and the PDF. The three views have everything at the same places. Examples are never printed.
- Measure label text only with `LabelFont`, and place it with `LabelStack`: at least 6 pt, never outside the label. Never stretch a design.
- Every line of label text has a `LabelFace` from `LabelFont.For`. Lines that PDFsharp can't draw (Hindi, Telugu, Arabic, Chinese and others) are outlines from `LetterShapes` in all three views. Never draw such a line as normal text in only one of them. If no font has a letter, tell the user.
- What the user changes is in a `LabelLook`, one for each design. Barcodes always stay black on white.
- The user's picture is a `LabelImage`, a copy in the app's own folder. Call `Keep` before saving a label. Never delete a picture that a saved label can have. Never keep the path of the original file. The placeholder for a picture is never printed.
- Prices are text: never change or calculate them.
- Print with `SheetPrinter` and XAML shapes and text, never with an image of the page. Never scale a page to fit: the only change of size is the user's own `PrintSize`. Wrong paper has a warning in the print window, and another one afterwards if `IsPaperRight` is false.
- What is printed comes only from a `LabelJob`, for the preview of the sheet, the print and the PDF. The stripes, "Used" and the label edges are only in `SheetPreview`, never in a `PageDrawing`.
- "Move right" and "Move down" are a `SheetMove`, saved for each sheet. The test page (`TestPage`) uses them too.
- The correction for printers that change the size of the page is a `PrintSize`, one for all sheets. Only `PrintSize.PutOn` puts it on a page, and only `PrintView.MakeOutput` calls it, for the printer, the PDF and the test page. The preview never has it. While it is on, the Print step always says so, and no text may tell the user to print at 100% (only `LineDialog` says to try it first).
- The app never goes online by itself. What it saves on the PC is in NOTES.md, for the privacy policy: keep that list right.
- Everything that prints or saves a PDF asks `PrintReminder.MayGoOnAsync` first.
- Save PDFs with `PdfFile.SaveAsync`: in the background, and never half a file.
- Count finished prints and PDFs only with `FinishedJobs.Add`, never test pages.
- The rating card comes only through `RatingPrompt`, by `RatingRules`. Everybody sees both "Rate this app" and "Send feedback": never ask first if the user is happy, never offer anything for a rating. Feedback emails have only the app name and version.
- A list is a `LabelList`: read only by `ExcelList` and `CsvList`, in the background, and the user's file is never changed. What goes where is a `ListPlan`, for the table, the preview and the print. Never save or log its path or its contents; a saved label has a `SavedList` with the file name only.
- A row with a blocking problem (`RowCheck.IsBlocked`) can never be ticked or printed. Every problem is shown in words, not only with colour.
- A `LabelJob` has one label for each row and the number of copies. Labels without a list are a job with one label.
- Make barcodes with `Barcode.Make` only. If one does not fit, tell the user: never squeeze it.
- Never guess missing digits of a barcode from a list, also not the check digit.
- Never copy label designs, sample products, prices, wording or artwork from other label apps. Use only our own designs and made-up products. Do not use label brand names in the app.

## UI
- Users are mostly older people and office clerks: plain words, clear text labels on buttons, no icon-only buttons for important actions.
- Light theme is the default, dark is optional, accent is #0B5CBE.
- All custom colours live in `Theme.xaml`, also those that the user can choose for a label, with the same keys for light, dark and high contrast. The colours printed on labels are there once, for every theme, and the code gets them through `LabelColours`. Styles are in `Styles.xaml`. No colours in pages or code.
- The approved screens are in `design/`. Follow them. The folder is not in the app package.
- All repeated user messages live in one place: `Messages.cs`, also the names and examples of the label fields. The app name is there, in Package.appxmanifest (VisualElements) and in `AssemblyTitle` in the csproj: change them together.
- Never use NumberBox or spin buttons. Number fields are plain TextBoxes with one X button that resets the value (`ResetBox`). Fields for the words on a label are a `WordBox`. `Numbers` reads them: "38.1", "38,1" and "2 5/8" are all right.
- A row of RadioButtons that is made for arrow keys uses `OneTabStop`. A search box is a `FindBox`.
- Messages about a print or a saved file are in a `NoteBar`, not in a dialog.
- High contrast: only the colours in `Theme.xaml`. `HighContrastAdjustment` is off for the window, dialogs (`AppTheme.Follow`) and printed pages, otherwise Windows puts dark boxes behind the words.
- Coloured words and icons on the page have `AccentTextBrush`, on `SoftAccentBrush` they have `SoftAccentTextBrush`.
- Messages for screen readers go through `ScreenReader.Say`. A picture of a label or a sheet is one picture with a name for them.
- What a page keeps for a list (rows, handlers) must be let go when there is another list. Otherwise the memory grows until the app is closed.
- No brush with a repeating gradient: WinUI then draws the colours beside it too dark.

## Files and folders
- Never use Process.Start to open folders. Use `ShowInFolder`, and only when the user asks for it.
- Names for new files come from `FileNames`.
- `promo/` is the user's own folder for Store images. It is git-ignored. Never read, move, delete, commit or test with its files.

## Errors
- There is only one crash log: `CrashLog.cs`. Never write label text, list contents or full user file paths to it. Keep its privacy filter.
- Caught errors: `CrashLog.Write(exception, context)`. It only logs; the app goes on. Pass `withMessage: false` where the error's message may have the user's text in it, such as reading a list or making a barcode. Crashes are always logged without their message.
- Use `RunLater` instead of DispatcherQueue.TryEnqueue, and `OnTick` instead of DispatcherQueueTimer.Tick. Wrap other callbacks from Windows in `CrashLog.Guard`.

## Reference project (READ-ONLY)
`C:\Users\Latheef\source\repos\PDFMergeSplit`: for the theme, settings, rating card, crash log, Show in folder and PDF code. Only read it. Never edit, build, run or commit anything there. Copy and adapt its code with this app's names and namespace.

## Testing
- Follow the safe-testing rules in NOTES.md.
- Every milestone ends with Debug and Release x64 builds with 0 warnings and 0 errors, and a test of the Release PACKAGED copy.
