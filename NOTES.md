# Notes

## Technical notes

### Project settings (LabelMakerPro.csproj)
- TargetFramework: net10.0-windows10.0.26100.0. Minimum Windows version: 10.0.17763.0.
- Platforms: x86, x64, ARM64, from the template. Only x64 is built and tested.
- PublishTrimmed and PublishAot: False in every configuration. The template had trimming on for everything except Debug. The publish profiles say nothing about either, so the csproj decides.
- PublishReadyToRun: False for Debug, True for everything else (template default).
- The three publish profiles are in git, as exceptions in .gitignore. They only name the platform and the output folder. Any other .pubxml stays ignored.

| Package | Version |
|-|-|
| Microsoft.WindowsAppSDK | 2.7.2 |
| Microsoft.Windows.SDK.BuildTools | 10.0.28000.3231 |
| Microsoft.Windows.SDK.BuildTools.WinApp | 0.9.0 |
| PDFsharp (MIT) | 6.2.4 |
| ZXing.Net (Apache 2.0) | 0.16.11 |
| ClosedXML (MIT) | 0.105.1 |
| System.Security.Cryptography.Pkcs (MIT) | 10.0.16 |

- PDFsharp asks for Pkcs 8.0.1, which has known security problems, so the newer one is named in the csproj.
- ClosedXML brings in DocumentFormat.OpenXml 3.1.1, ClosedXML.Parser 2.0.0, ExcelNumberFormat 1.1.0, RBush.Signed 4.0.0 and System.IO.Packaging 8.0.1 (all MIT) and SixLabors.Fonts 1.0.0 (Apache 2.0).
- `dotnet list package --vulnerable --include-transitive` found nothing on 26 December 2026, and `--deprecated` nothing either.
- The csproj leaves out the parts of PDFsharp that the app does not use. Two of them have fonts inside.

### App name
- `Messages.AppName` sets the window title, the title bar and the About text. Package.appxmanifest has the same name in the DisplayName of VisualElements, and the csproj in `AssemblyTitle` (for Task Manager). The DisplayName in Properties is the longer name in the Store.
- The identity is that of the Store: see "Store packaging".

### Crash log (CrashLog.cs, adapted from PDFMergeSplit)
- Packaged: `%LOCALAPPDATA%\Packages\<package family name>\LocalState\crash.log`. Not packaged: `%LOCALAPPDATA%\LabelMakerPro\crash.log`. Removing the app package also deletes the log.
- An entry has: time, app version, Windows version, context, exception type, code, message and stack trace, also of inner exceptions.
- App.xaml.cs calls `CrashLog.Start(this)` before anything else.
- Crashes on the UI thread, in async methods, timers, `RunLater` and other threads are logged, then a message is shown and the app closes with exit code 1. Before the window is there it closes without a message. Errors in tasks that nobody waited for are only logged.
- Privacy filter (`RemovePrivate`): text in quotes, paths, file names and the Windows user name become `<removed>`. Add the extension to `PathPattern` when the app gets a new file type. PDFMergeSplit never logs the message; here it is logged after the filter for errors that the app has caught, and never for crashes and for tasks that nobody waited for: nobody knows what is in it.
- The filter can't recognize label text that a message has without quotes. Use `withMessage: false` there.
- Above 100,000 bytes the oldest entries are dropped and about the newest 50,000 characters are kept, in whole entries.
- It can't see crashes inside WinUI itself. Look in the Windows event log too (Application Error).

### Window (MainWindow, MainPage, WindowPlacement.cs)
- First size 1280 x 720, smallest 900 x 600 (at 100 % scale). Size, place and maximized are saved when the window closes. If that place is on no screen any more, the window opens in the middle of the main screen.
- The window shows first, and `MainPage` is made after its first frame.
- `StepButton` has three states: Done (tick, can be clicked), Here and Later. Going back makes the later steps unfinished again.
- Side menu: New label and My labels at the top, Rate this app (a button, not a page) and Settings at the bottom. Arrow keys move the focus, Space or Enter opens the page.
- New label goes from Settings back to the step where the user was, and from My labels too if there is unsaved work. Otherwise it starts a new label at step 1, and asks first if there is unsaved work.
- In a small window the number of labels in the bottom bar has two lines, so that all four buttons of the Print step fit.

### Theme (Theme.xaml, Styles.xaml, AppTheme.cs, adapted from PDFMergeSplit)
- Light is the default. `AppTheme.Choose` changes it at once and saves it. Dialogs need `AppTheme.Follow`; `Dialogs` does that.
- The accent is the app's own: Theme.xaml sets `SystemAccentColor` and its six shades.
- Lowest contrast: text 5.1:1 (quiet text on the preview area, light), borders of controls 3.2:1 (light, on the background). Edges of labels on paper 3.6:1. `LineBrush` is fainter on purpose: it is only for dividing lines and the edges of cards, which also have a picture and text.
- High contrast uses only the colours of Windows. Windows would also put a dark box behind all words, also on the labels and in print. `HighContrastAdjustment` = None turns that off, but only on an element and what is in it, not for the whole app: it is on the first Grid of MainWindow, on each dialog (`AppTheme.Follow`) and on each `XamlPage`. Tested with the black theme of Windows.
- `ScreenReader.Say`: pages and UserControls have no automation peer, so a message from them is heard by nobody. It then comes from the element that has the focus.
- Scroll bars stay visible: see the style in Styles.xaml. `ScrollBars` draws them when a smaller window or more content makes them necessary: WinUI alone would wait for the first scrolling.

### Settings file (AppSettings.cs)
- `settings.json` in LocalState, beside crash.log. In it: theme, units, last list and sheet, place of the window, own sizes in millimetres, the move of each sheet, the size correction, whether the print size reminder is off, the number of finished jobs and of the labels on them, and what is known about the rating card.
- Deleting an own size keeps its move: a saved label can still have that sheet.
- Every change reads the file again, changes one thing and writes it at once, through `settings.json.new`. So two open windows don't undo each other's changes.
- Damaged file: it is copied to `settings.damaged.json` (over an older copy) and the app starts without settings. If only some own sizes are wrong, those are dropped and the rest is kept.
- If Windows doesn't let the app read the file, it is not overwritten: changes count until the app closes.
- Removing the app package deletes it.

### What the app saves on the PC, and what it sends (for the privacy policy)
The app has no account, no advertising and no statistics, and there is no code in it that goes online. All of its own files are in `%LOCALAPPDATA%\Packages\<package family name>\LocalState`. Windows deletes that folder when the app is uninstalled.

| File | What is in it | Until when |
|-|-|-|
| `settings.json` | theme, units, last sheet, size and place of the window, own sheet sizes with the names the user gave them, moves and size correction of the printer, whether the reminder is off, the number of finished jobs and labels, and when the rating card was shown | uninstalling |
| `settings.damaged.json` | a copy of a settings file that could not be read | the next damaged one, or uninstalling |
| `Labels\<id>.json` | only after "Save label": the name, the words, prices, barcode numbers and the look, the measurements of the sheet, and the date. With a list also the file name of the list without its folder, and all of its rows | Delete in My labels, or uninstalling |
| `Labels\Damaged` | label files that could not be read | uninstalling |
| `Pictures` | a copy of a logo or picture that the user adds, at most 2000 dots, without place or camera data | Remove or Change. A copy that no saved label has is deleted at a later start |
| `crash.log` | only after an error: time, versions of the app and Windows, kind of error and place in the code. No label text, no list contents, no full paths | the oldest entries go above 100,000 bytes; uninstalling |

- Files with the end `.new` are there for a moment while one of these is written.
- PDFs are only where the user saves them. A `.tmp` file is beside them for a moment.
- The user's lists and pictures are only read, never changed.
- Three things leave the app, each only after a click of the user: "Send feedback" opens the user's own email app with the address and the name and version of the app; "Rate this app" opens the rating window of the Microsoft Store; Print gives the pages to Windows and the printer. "Show in folder" opens the folder in Windows.
- Labels and lists are never sent to anybody by the app. The Store and Windows can have their own crash statistics, which the user sets in Windows.

### Label sheets (LabelSheet.cs, SheetLists.cs)
In millimetres from the top left corner of the paper. Label 1 is at the top left, label 2 is to the right of it. `GetLabel(number, moveRight, moveDown)` gives the place; the corrections can be negative. The lists are in the order of the cards.

A4, 210 x 297 mm:

| Labels | Columns x rows | Label | Left, top margin | Step across, down |
|-|-|-|-|-|
| 21 | 3 x 7 | 63.5 x 38.1 | 7.25, 15.15 | 66, 38.1 |
| 24 | 3 x 8 | 63.5 x 33.9 | 7.25, 12.9 | 66, 33.9 |
| 14 | 2 x 7 | 99.1 x 38.1 | 4.65, 15.15 | 101.6, 38.1 |
| 12 | 3 x 4 | 63.5 x 72 | 7.25, 4.5 | 66, 72 |
| 8 | 2 x 4 | 99.1 x 67.7 | 4.65, 13.1 | 101.6, 67.7 |
| 65 | 5 x 13 | 38.1 x 21.2 | 4.75, 10.7 | 40.6, 21.2 |
| 1 | 1 x 1 | 210 x 297 | 0, 0 | full page |
| 2 | 1 x 2 | 199.6 x 143.5 | 5.2, 5 | 199.6, 143.5 |
| 4 | 2 x 2 | 99.1 x 139 | 4.65, 9.5 | 101.6, 139 |
| 6 | 2 x 3 | 99.1 x 93.1 | 4.65, 8.85 | 101.6, 93.1 |
| 10 | 2 x 5 | 99.1 x 57 | 4.65, 6 | 101.6, 57 |
| 16 | 2 x 8 | 99.1 x 33.9 | 4.65, 12.9 | 101.6, 33.9 |
| 18 | 3 x 6 | 63.5 x 46.6 | 7.25, 8.7 | 66, 46.6 |
| 12 round | 3 x 4 | 63.5 | 5.25, 14.75 | 68, 68 |
| 15 round | 3 x 5 | 51 | 26.5, 17 | 53, 53 |
| 24 round | 4 x 6 | 40 | 16, 13.5 | 46, 46 |
| 35 round | 5 x 7 | 37 | 8.5, 13 | 39, 39 |

US Letter, 8.5 x 11 in, here in inches (the code turns them into mm):

| Labels | Columns x rows | Label | Left, top margin | Step across, down |
|-|-|-|-|-|
| 30 | 3 x 10 | 2 5/8 x 1 | 0.1875, 0.5 | 2.75, 1 |
| 10 | 2 x 5 | 4 x 2 | 0.15625, 0.5 | 4.1875, 2 |
| 20 | 2 x 10 | 4 x 1 | 0.15625, 0.5 | 4.1875, 1 |
| 80 | 4 x 20 | 1 3/4 x 1/2 | 0.28125, 0.5 | 2.0625, 0.5 |
| 14 | 2 x 7 | 4 x 1 1/3 | 0.15625, 0.8333 | 4.1875, 1 1/3 |
| 6 | 2 x 3 | 4 x 3 1/3 | 0.15625, 0.5 | 4.1875, 3 1/3 |
| 1 | 1 x 1 | 8 1/2 x 11 | 0, 0 | full page |
| 20 round | 4 x 5 | 1 1/2 | 0.5, 0.75 | 2, 2 |

- Checked on 25 December 2026. A4: all 17 are exactly as in the templates that a UK label maker publishes. US Letter: compared with an open template database and a template site.
- **80 labels** has the values of both sources since M3A. Published differently: **30 labels**: the database has 0.15625 left and 2.78125 across (0.8 mm at the outer columns); the site has our values. The user decided to keep ours.
- The template database has other margins for some A4 sheets too: mostly within 1.3 mm, and 7.1 instead of 9.5 mm at the top of the sheet of 4. We follow the label maker, whose sheets are centred. Makers also change label heights by 0.1 to 0.5 mm. That is what the correction in the Print step is for.
- Calculated for every sheet: no label goes over the edge of the page, none overlap, and the labels are in the middle of the page.
- The corner radius (1.5 mm) is a guess. The coloured panels of the designs follow it, also in print.

### Sheet step (SheetView, OwnSizeForm, SheetSearch.cs, OwnSize.cs)
- First start: US Letter and inches if the country in the settings of Windows is the US or Canada, otherwise A4 and millimetres (`Units.cs`).
- Search: a number that is the number of labels of a sheet finds only those sheets. Otherwise the width or height, exact ones before ones that only start like that. Two numbers with x between them are width and height, in either order. Own sizes are also found by name.
- For the round jar label, round sheets come first (`ShowRoundFirst`). The chosen sheet stays chosen.
- The chosen sheet stays chosen if the search doesn't find it. The preview always shows what Next will use.
- Own sizes: 1 to 50 labels in a line, labels from 3 mm. Up to 0.05 mm over the edge of the page is not an error, because inches are rounded. Round labels have one size, the width.
- `OwnSizeForm.Field` keeps the value beside its text, so changing the units back and forth changes nothing.
- Next saves the size that is still in the boxes. Without a save they keep what was typed until the app closes.
- A saved label brings its own measurements. If its sheet is in no list any more, because the own size was deleted or changed, it is the first card, with the mark "From this label". New label takes it away.
- WinUI's own X in a TextBox is hidden when the box gets the keyboard, not when it loads: a box that is hidden then has no parts yet.

### Design step (DesignView, LabelDesign.cs)
- `LabelDesign.All` has the ten designs with their fields. Address is chosen at the start. A filter doesn't change the choice, and its name is at the bottom of the window.
- The pictures on the cards are real labels from `LabelLayout`, with the examples as words (`LabelView.Sample`).
- The grid of the cards, here and in the Sheet step, is 6 wider than its room (`Margin` of the `ItemsWrapGrid`). At 125 and 150 % it rounds, and without that the last card of a line went to the next one at some widths of the window.
- The filter buttons are one Tab stop. That turns off WinUI's own arrow keys, so `OneTabStop` handles them. The Look panel uses it too.

### Edit step (EditView, WordBox, LabelWords.cs)
- `LabelWords` keeps the words of all designs by field, until New label, until another label is opened or until the app closes. Designs with the same `LabelField` share its words. Price and New price are the same field.
- OFFER and Before are in their boxes from the start and are printed. They don't count as something typed.
- While nothing is typed, the preview shows all examples. From the first word on, empty fields are gone from the label, in the preview and in print, and the other words use their room (up to 35 % larger). The examples stay in the boxes.
- Barcode: the same. Only while a number is wrong, the pale example is in its place. Blank never shows an example of a barcode.
- Offer price tag: the thin line needs both prices, and "Before" needs an old price. A panel without words is left out, and with only prices the whole label is the panel.
- Next is off while there is nothing to print (a picture alone is enough) and while the barcode is wrong or doesn't fit. A text that is too long doesn't turn it off: it is printed as in the preview, with "...".

### Look panel (LookPanel, ColourRow, LabelLook.cs, LabelColours.cs)
- `LabelLooks` keeps one `LabelLook` for each design, until New label, until another label is opened or until the app closes. Null in a `WordLook` means: as in the design.
- Below a width of 980 for the Edit step, the panel is below the fields. The limit grows with the text size of Windows.
- Fonts: the ten in `LabelFont.Choices` that are installed with all four faces and whose licence bits (fsType) allow them in a PDF.
- A chosen size counts before the sizes of the other texts: those shrink first, down to 62 %. If it still doesn't fit, the largest size in half points is used and the panel says so. "Automatic" is the size of the design.
- The two address designs have the parts "First line" and "Other lines" (`LabelDesign.LookParts`), each with its own look. The first line is bold in the design. While neither has a chosen size, both keep the same size.
- Words on a coloured part: if the user changed the colour of the part and not that of the words, `LabelColours.ReadableOn` takes black or white.
- Border: 1 mm inside the edge, less on tiny labels, at most 0.4 mm thick.
- Back to the original look keeps the picture. Its undo works until the next change.

### Print step (PrintView, SheetPreview, LabelJob.cs, TestPage.cs, NoteBar, PdfFile.cs)
- `LabelJob`: the sheet, the labels, the first empty label, the copies of each label (at most 2,000 labels in all), the move, and with or without outlines. `GetPage` makes each page, `IndexAt` says which label is at a place. Without a list there is one label. With a list there is one for each ticked row, and its copies come one after the other. The warnings about edges look at all labels.
- With a list the box is "Copies of each label", 1 at the start and for another list. "Open again" keeps it.
- Between `Reset` and `Start` there are no labels and `Check` does nothing. Before M6 the switch for outlines read the old number then.
- The count starts as one full sheet from the first empty label, and stays that when the first label changes. A number that the user typed stays.
- "2,000", "2.000" and "2 000" are all 2000 in the count box.
- On the same sheet, everything is still there when the user comes back to this step. The message of the last print or PDF is not. Another sheet starts at label 1.
- The preview: the page as it is printed, and over it the edges of the labels. The edges stay in place when the printing is moved, so the user sees the move.
- Arrow keys, Home and End choose the first empty label. For screen readers, the preview is a slider "First empty label".
- Moves: -10 to 10 mm. A wrong number in any box turns Print and Save as PDF off. Moving a part of a label off the paper is only a warning.
- Outlines are 0.2 mm and dark grey, exactly on the edge of the label. Off at the start.
- `LabelJob.HasColourAtSide`: a coloured part, a picture or a border is less than 6 mm from the left or right side of the paper, with the moves. Then one quiet line says that a thin white strip may show. White parts, words, barcodes and "Print outlines" don't count.
- Test page: the middles of the outer marks are exactly 100 mm apart. The help text is on the page too. Not counted as a finished job. With a size correction it has other words and says how large the correction is.
- `PrintView.Output` is what goes to the printer or into a PDF. `MakeOutput` makes it for labels and for the test page.
- `PdfFile` makes the PDF in memory, writes it beside the target as `<guid>.tmp` and then gives it its name. It looks first if the target is free. After Cancel or an error the empty file from the save window is removed.
- Windows itself refuses a folder without rights in the save window. The app's own message comes for a file that can't be replaced.
- Drawing the preview: 0.13 s with 80 labels. Above 100 labels it is drawn in parts of 100 with low priority, so keys and clicks come first, and the next change drops the rest. With 2,000 tiny labels the longest wait of the window is 0.08 to 0.13 s.

### Print size reminder (PrintReminder.cs, PrintSizeDialog)
- Before the print window and before the save window, for labels and for the test page. One setting for all, `HidePrintReminder`, with a switch in Settings.
- The box "Don't show this again" counts only with Continue.
- Continue has the focus. Windows would choose the box, and a Space that was meant for the button before would tick it.
- The line about Custom has the full size of the sheet's paper, 210 x 297 mm or 8.5 x 11 in (`Messages.OnlyCustom`): some printers ask for a width and a height there instead of a percentage. Not tried on such a printer yet.
- With a size correction it has other words and no drawing: Actual size or 100% would be wrong then. The same for the blue note, the message after saving a PDF and the text about the test page.
- The Print step is busy while it is open, so the rating card can't come.

### Size correction (PrintSize.cs, LineDialog)
- For printers that always make the page smaller or larger. The user types the length of the 100 mm line on the test page, 85 to 110 mm. 99.8 to 100.2 is right.
- Factor = factor before x 100 / length, 0.90 to 1.15 in total. If the total is within 0.2 % of 1, the correction is turned off.
- The length must come from a test page that was printed with the correction that is on now. The dialog says so, and the test page says which one it has. The app can't check it: typing 97 twice for the same page corrects twice.
- `PutOn` makes every `PageItem` larger or smaller around the middle of the page, with its lines and letters. The moves are in the page already, so they grow too: 2.0 mm is 2.06 mm in the PDF and 2.0 mm on the paper.
- Barcodes: on the paper the bars have the width that `Barcode` gave them, so whole printer dots stay whole and nothing is below the smallest bar. In the PDF itself the bars are larger or smaller by the factor.
- Without a correction `PutOn` gives back the same page.
- `LabelJob.IsTooLargeWith`: the outer labels don't fit on the larger page. Then the box with the moves says so. With 3.1 % this happens on the sheet of 8 from about 1.5 mm to the side.
- `OnPaper` turns the part that the printer can reach into places on the paper, for `IsCutBy`. How real drivers report that part when they shrink the page is not known.

### Picture (LabelImage.cs, PictureMark.cs)
- PNG, JPG and BMP, by content and not by file name. At most 100 MB and 400 million dots. Files with a missing end are refused, because Windows would show half a picture.
- It is turned as the phone says, made smaller to 2000 dots on the longer side, and written again as PNG or JPG in `LocalState\Pictures`. So no place or camera data stays in it.
- The copy is deleted with Remove, Change and New label, unless it was in a saved label. After closing the app it is left, and the next start deletes the copies that no saved label has (`RemoveOld`). A copy that another window uses is locked.
- `Keep` is called before a label is saved. It makes sure that the copy is there.
- One picture for each design, in the white part of the label. If there is no room it gets smaller, at least 4 mm on the longer side where the label is large enough, and the panel says so.
- Return address with logo: without a picture, the pale placeholder is in the preview only. Its room stays free in print, so that both are the same.
- Drop: `EditView.DropAsync` has the whole code without the events of Windows. Test that, never with a real drag.

### Saved labels (LabelFile.cs, LabelStore.cs)
- One file for each label: `LocalState\Labels\<id>.json`. In it: the version, name, date of the last change, design, kind of barcode, the words and looks of all designs (only what was changed), the names of the pictures, the whole sheet in millimetres, and the number of labels (nothing for one full sheet). Not in it: the first empty label, the move and "Print outlines".
- `LabelFile.Read` checks everything. A damaged file goes to `Labels\Damaged`. One with a higher version stays where it is. The page My labels says how many labels are not shown.
- Written to `<id>.json.new` and flushed to the disk first, then renamed. If that fails, the old file is still whole and the user is told.
- `LabelStore.PicturesInUse` gives null if one file can't be read or is in `Damaged`: then `RemoveOld` deletes no picture at all. Two labels can have the same picture.
- A picture that is missing: the label opens without it, and a message says so. A font that is missing: the usual one.
- With a list also a `SavedList`: the file name without its folder, the columns, all rows with their cells and ticks, the copies. The label opens and prints without the Excel file. "Open again" is not there then, because the path is not known.
- `NewestVersion` is 2, but only labels with a list are written as version 2, all others still as 1. An older app would open a label with a list, lose the rows and save it without them.
- Raise `LabelFile.NewestVersion` only if an older app could not read the file any more. New fields with a default value don't need it. Don't rename the values of the enums in the file: `DesignKind`, `LabelField`, `BarcodeKind`, `PaperSize`, `LabelShape`, `PicturePlace`, `PictureSize`, `TextSide`.

### Unsaved work (MainPage)
- A label that was never saved: something is typed or a look is changed. A saved one: `LabelFile.Content` is different from the content when it was opened or saved. So going back to the old words is no change, and neither are the used labels of a sheet.
- `MayLeaveAsync` asks for New label, for opening another label and for closing the window (`AppWindow.Closing`). Opening the label that is in the steps already goes on with it.
- Closing while another dialog is open cancels that one and then asks.
- "Saved" is on the button Save label for 2.5 seconds.

### My labels (MyLabelsView, LabelCard.cs)
- The files are read each time the page opens. A card makes its picture when it first comes on the screen, with the picture of the user in at most 600 dots.
- 100 labels (Release packaged copy): the list in 0.2 s, the pictures on the screen in 0.3 s, the longest wait while scrolling 0.06 s, about 250 MB.
- Search: every word must be in the name or on the label. Only the words of its own design count.
- A label with a list has its first row as the picture and "List, 48 rows" in the line of the sheet, so that all cards have the same height.
- Rename keeps the date, so the label keeps its place. A copy is new and comes first.
- Tab goes through all buttons of the cards, and so do the arrow keys. Before M7, Tab went into the cards only once, and then on to the next part of the page.
- `x:Bind` doesn't work for a menu in the resources of a page: it crashed. The More menu is an attached flyout.

### Rating card (RatingCard, RatingPrompt.cs, RatingRules.cs, Feedback.cs, adapted from PDFMergeSplit)
- `RatingRules`: the first time from 3 finished jobs on, then after 10 more jobs and 14 days, at most 3 times. "Rate this app", also in the menu and in Settings, and "Don't ask again" end it for good. "Send feedback", Esc and everything else count as "Maybe later".
- `RatingPrompt`: 2 seconds after a print or PDF without any problem. Not if the user has done something in the Print step meanwhile, has left it, or if a dialog or menu is open: then the next finished job tries again. If another program is in front, also after Show in folder, it waits until the user is back, and then 2 seconds.
- The number on the card is `FinishedJobs.Labels`: all labels printed or saved as PDF on this PC.
- Windows sets the focus on the first button at different moments. `GettingFocus` changes it to "Maybe later".
- The animation ends after one second. None if animations are off in Windows (`Animations`).
- `RequestRateAndReviewAppAsync` is called only in a copy from the Store: in others it can end the app inside Windows. They get a message.
- The email has only the name and version of the app, in its subject. Without an email app a dialog shows the address with Copy.

### Other languages (LabelFont.cs, LetterShapes.cs)
- PDFsharp draws one letter after the other from one font. So only Latin, Greek and Cyrillic lines that the font has completely are real text. All other lines are shaped by Windows (Uniscribe) and drawn as outlines, the same ones in the preview, on the printed page and in the PDF. They are sharp at every size, but such a line can't be searched or copied in the PDF.
- Fonts for missing letters: Segoe UI, Nirmala UI and others, all from Windows. Chinese characters: Japanese font if there is kana on the label, Korean with hangul, otherwise by the languages of Windows, and Simplified Chinese if those say nothing.
- Right to left: the first text of a stack that has a direction decides. Its words then stand on the right, unless the user chose a side. The barcode and the panels keep their places.
- Letters that no font has are empty boxes, and the message is below the field.
- For some rare scripts (Adlam was one) Uniscribe gives an error for a font instead of "missing". It counts as "this font can't". Before M7 the app crashed there. 312 blocks of Unicode were typed without an error.
- Compared with the text of WinUI itself (30 pt): Hindi, Telugu, Arabic, Russian and Greek have the same shapes and the same width within 2 of 575 units, Japanese within 2.4. In Chinese, digits and spaces come from Segoe UI and not from the Chinese font, so the line is 1 to 2 % shorter.

### How a label is arranged (LabelLayout.cs, LabelStack.cs, LabelPanel.cs)
- `LabelLayout` has some arrangements for each design, for wide (2.2 : 1 and more), normal, tall (less than 1.2 : 1) and round labels. It takes the first good one: the barcode fits, no text is shortened, no word is broken and all text has at least 62 % of its normal size. If none is good, the best one.
- Text sizes are for a label of 63.5 x 38.1 mm and grow or shrink with the label. Largest: 96 pt for names, titles and prices, 48 pt for other text. Smallest: 6 pt.
- Free inside the edge: 2 mm, on large labels 4.5 % of the shorter side. Round: 3 mm or 6 %. Own sizes under 12.5 mm (round: 19 mm) have less.
- `LabelStack` puts things below each other. In a circle each line has the room that is there at its height. Order: two lines, then smaller text, at 6 pt also a break inside a word, then "...". Lines never break inside a number such as 1 299. Prices get smaller, down to 60 %, before they break.
- On round labels the coloured panel of the offer and the file label is at the top. On tall labels too for the offer.
- `LabelPanel` cuts panels out of the shape of the label. Round corners are 30 short lines each.
- Main text is pure black, not #111111 as in the design pictures: laser printers print dark grey as dots.

Which designs don't fit, with the example words (calculated). "Barcode" means that the user sees "This label is too small for this barcode":

| Design | Sheets |
|-|-|
| Offer price tag, with EAN-13 | A4 65, 15 round, 24 round, 35 round; Letter 80, 20 round: barcode |
| Price tag, with EAN-13 | A4 24 round, 35 round; Letter 80, 20 round: barcode |
| Barcode label and Blank, with EAN-13 | A4 35 round; Letter 80, 20 round: barcode |
| QR code label, short web address | Letter 80: barcode |
| Round jar label | A4 65, Letter 80: text shortened or left out |
| Address, Return address, Name badge, File label | fit everywhere |

Without a barcode the price tags, the barcode label and Blank fit everywhere. A Code 128 with 22 letters needs a label about 75 mm wide.

### Licences (Assets\Notices.txt)
- Shown in Settings. Covers all libraries, .NET 10 and the Windows App SDK. ClosedXML.Parser has no licence file in its package: the text has the MIT licence that the package names, with its author.

### Pages: one drawing, two outputs
- `PageDrawing` says what is on a page, in millimetres. `PdfPages` makes the PDF from it and `XamlPage` the printed page. Add new kinds of content to both.
- `LabelJob.GetPage` puts the labels on the pages.
- `PageItem.MustBeWhole` is the place of words, barcodes and pictures: `LabelJob.IsCutBy` compares it with what the printer can reach.
- Text is Segoe UI unless the user chose another font. PDFsharp finds no fonts by itself, so `LabelFont` has a font resolver, which gets the font files from Windows.
- `LabelFont` adds up the letter widths from the font. XamlPage turns off kerning and ligatures, because PDFsharp has none. Both start a text at `TextItem.Left`, so centred text is at the same place too.
- Room between letters: CharacterSpacing in XAML, one letter after the other in the PDF.
- The PDF asks PDF programs to print at the real size (PrintScaling None). Not every program follows that.
- XamlPage turns layout rounding off: it would move labels by up to half a unit (0.13 mm).

### Printing (SheetPrinter.cs)
- Chosen method: **XAML shapes and text (A)**, not the PDF page as a 600 dpi image (B). Measured with Microsoft Print to PDF:

| | A: XAML shapes | B: 600 dpi image |
|-|-|-|
| Largest error | 0.008 mm | 0.041 mm |
| Small text and bars | sharp, real text | soft grey edges |
| File size of the print, A4 / Letter | 0.18 / 0.18 MB | 1.33 / 1.15 MB |

- The print window of Windows puts the page on the paper at its real size and at the corner of the paper. With this printer it does not scale or move it.
- It uses the paper size and direction that the app asks for, and shows the paper size because the app adds that option.
- **Wrong paper, before printing:** `Warn` sets `WarningText` of the paper size (or of the direction, for a page that lies on its side) each time Windows asks for the pages. The yellow text is below the option at once, also with the box below turned off. Print stays on: an `ErrorText` would turn it off, also for a printer that reports its paper wrong.
- **Wrong paper, afterwards:** `PrintOutcome.IsPaperRight` is false, and the message names both papers.
- "Let the app change my printing preferences" is on by default. If the user turns it off, the paper is the printer's own (Letter on the test PC), also for an A4 sheet. Windows remembers it: the box stays off, also after a cancelled print, until a print with the box on.
- Pages are added one by one with `RunLater`, so the window can be used. From 20 pages on there is a progress bar.
- "No printer" comes from EnumPrinters, before the print window opens.
- With Microsoft Print to PDF, PageSize and ImageableRect are the same: the whole paper. Real printers have margins that they can't reach.
- "Sent" means that Windows took the pages, not that the paper came out.

### Measured (Release packaged copy, 600 dpi, limit 0.3 mm)
Paper size, 4 crosses near the page corners, the 100 mm line and all 4 edges of 7 labels on each of the three sheets of M1 (all 8 on the sheet of 8, with marks 3 mm inside them). "A4" is the sheet of 21:

| | Largest difference |
|-|-|
| PDF, A4 / Letter | 0.004 / 0.002 mm |
| PDF moved 2.0 right and 1.0 up, A4 / Letter | 0.007 / 0.004 mm |
| Printed with A, A4 / Letter | 0.004 / 0.008 mm |
| Printed with A, A4 moved 2.0 right and 1.0 up | 0.007 mm |
| A4 with 8 labels, PDF / printed with A | 0.008 / 0.008 mm |
| Printed with B, A4 / Letter | 0.041 / 0.041 mm |

This is without a real printer. Paper feeding adds its own error.

**On real paper** (December 2026, by the user): the test page of the A4 sheet of 8, printed at a print shop at 100 %. Real stickers have the same size as the printed boxes, and the barcodes were read from a photo. That printer left about 5 mm at the left and right side of the paper white, so the outer label edges were missing.

**On real label sheets** (26 December 2026, by the user): "Print shop 2 - real labels.pdf" on a sheet of 8 labels. The barcodes read well. The Canon printer at the shop was set to "Fit to page" and made the page about 3 % smaller: the top row was about 4 mm too low and the bottom row about 4 mm too high. It offered only "Fit to page", "Fit to width" and "Custom". That is why there are a reminder and a size correction.

**"Evening 3"** (26 December 2026, by the user): labels made 3.1 % larger for a printer that shrinks the page. On the printer of a second shop they came out too large, with "Fit to page" and with "Custom 100", because that printer does not make pages smaller.

**"Evening 4"** (26 December 2026, by the user): normal size, no correction, printed with "Custom 100" on a real sheet of 8 labels. It fits: about 1 mm too high and about 0.5 mm too far left, which is the paper feed.

The size correction, for printers that only offer "Fit to page", is still not proven on paper.

M3A, the nine designs on the sheet of 21, with normal and with very long words (21 different labels, 115 texts and barcodes, edges of the ink at 600 dpi):

| | Largest difference |
|-|-|
| Preview against the PDF | 0.111 mm |
| Printed with A against the PDF | 0.127 mm |

All lines break at the same places. All 12 barcodes (EAN-13, UPC-A, Code 128, QR) were read at 300 dpi from both.

M3B, 21 different labels on the sheet of 21: the ten designs, the seven languages, pictures, borders, other fonts and very long words:

| | Largest difference |
|-|-|
| Preview against the PDF | 0.085 mm |
| Printed with A against the PDF | 0.085 mm |

All 14 barcodes were read from both. Calculated: 57,800 labels (ten designs, every sheet, with and without empty fields, a picture in each place, sizes from 6 to 96 pt, very long words, Hindi, Arabic and Japanese) without an error. The label needs about 30 ms at most for each keystroke.

M4, through the Print step of the app, offer tag with EAN-13 and outlines, all 4 edges of every label at 600 dpi:

| Sheet | Save as PDF | Printed |
|-|-|-|
| A4 21 | 0.016 mm | 0.016 mm |
| A4 8 | 0.017 mm | 0.017 mm |
| A4 12 round | 0.016 mm | 0.016 mm |
| US Letter 30 | 0.001 mm | 0.008 mm |
| A4 21, moved 2.0 right and 1.0 up | 0.016 mm | 0.016 mm |

- Each of the first four: a full sheet from label 1, from label 5, 1 label at 5, and 40 labels from 5 on 2 to 6 sheets. All barcodes were read from every label, and the places without a label are empty.
- Test page of the sheet of 8, saved / printed: 0.023 / 0.036 mm.
- 2,000 labels with a picture (0.2 MB) and a barcode on 250 pages: PDF in about 1 second, 2.2 MB, with the picture in it once. All 2,000 barcodes were read. Printing 250 pages without a picture takes about 50 seconds with Microsoft Print to PDF, and the window can be used meanwhile.

M5B, the size correction for a line of 97 mm. The printer is imitated: each page of the PDF is drawn at 97 % around its middle, at 600 dpi. Full sheets with outlines, all edges of all labels, limit 0.3 mm:

| Sheet | Largest difference | Moved 2.0 right and 1.0 up | 100 mm line | Barcodes read |
|-|-|-|-|-|
| A4 8 | 0.038 mm | 0.038 mm | 100.02 mm | 8 of 8 |
| A4 21 | 0.032 mm | 0.032 mm | 100.02 mm | 21 of 21 |
| A4 65 | 0.044 mm | 0.039 mm | 100.02 mm | 65 of 65 |
| US Letter 30 | 0.021 mm | 0.017 mm | 100.00 mm | 30 of 30 |

- With the move, the right edge of the last column of A4 8, A4 65 and US Letter 30 is no longer on the page and was not measured. The app warns about it.
- Printed with Microsoft Print to PDF, A4 8: 0.038 mm, line 100.02 mm.
- A second correction on top (97, then 99), A4 8 at 96.03 %: 0.036 mm, line 100.02 mm. A line of 103 mm, at 103 %: 0.027 mm.
- Narrowest bar on the paper: 0.265 mm (A4 65 and US Letter 30), the same as without a correction. The smallest allowed one is 0.264 mm.
- Correction off: the PDFs of all four sheets and their test pages are the same as from the version before, byte for byte except dates and ids.

M6, lists. Every barcode and every text of every label was read back and compared with its own row, and the places without a label are empty:

| List | Save as PDF | Printed with Microsoft Print to PDF |
|-|-|-|
| 8 rows, 1 left out, 3 copies from label 6, A4 8, outlines | 21 of 21, 0.021 mm | 21 of 21, 0.021 mm |
| 100 rows, 5 left out, 3 copies from label 10, A4 21, outlines | 285 of 285, 0.042 mm | 285 of 285, 0.042 mm |
| 8 rows, 1 left out, size correction for 97 mm | 7 of 7, 0.021 mm | not tested |

- A single label without a list, with outlines: no different dot at 300 dpi from the version before.
- 2,000 rows: opening 0.2 s (.csv 0.01 s), all labels 0.6 s, after a change of a column 0.3 to 0.6 s, PDF of 96 pages 0.8 s and 1.6 MB. In the window 300 to 450 MB of memory.

M7, the whole app through its own buttons, Release packaged copy. Every label has outlines, all 4 edges measured at 600 dpi, saved as PDF / printed with Microsoft Print to PDF:

| What | Largest difference | Barcodes and QR codes read |
|-|-|-|
| The ten designs, each with another look | 0.267 / 0.267 mm | all of the 5 designs with a code |
| A4 8 | 0.168 / 0.168 mm | 8 of 8 |
| A4 21 (offer price tag) | 0.160 / 0.160 mm | 21 of 21 |
| A4 65 | 0.015 / 0.015 mm | 65 of 65 |
| US Letter 30 | 0.170 / 0.171 mm | 30 of 30 |
| A4 12 round, QR | 0.016 / 0.016 mm | 12 of 12 |
| Own size 4 x 10, 45 x 25 mm | 0.015 / 0.017 mm | 40 of 40 |
| List of 8, 2 copies from label 6, moved 1.0 right and 0.5 up | 0.171 / 0.171 mm | 16 of 16, with the words of their rows |
| List of 100 | 0.160 / 0.160 mm | 100 of 100, with the words of their rows |
| List of 100 with the correction for 97 mm | 0.165 / 0.165 mm | 100 of 100 |

- The larger values are at labels with a coloured panel: there the dark outline is on the edge of the colour, and the measurement finds the edge less exactly.
- Test page: the middles of the outer marks are 100.0 mm apart, with the correction for 97 mm 103.1 mm.
- Memory: a run of more than 15 minutes with all of the tests above, and then the same work again and again: it goes up to about 320 MB, stays between 312 and 341 MB, and there was no crash.log.

### Barcodes (Barcode.cs)
- ZXing.Net only gives the pattern. The bars are drawn as shapes.
- Thinnest bar: EAN-13 and UPC-A 0.264 mm, Code 128 0.25 mm, QR square 0.4 mm. Bars are at least 10 mm high. If that doesn't fit, the result is `DoesNotFit` and nothing is drawn.
- `Barcode.GetSmallest` says how much room a barcode needs. Wider bars need more height for their digits, so `Make` takes narrower ones on a low label.
- Widest bar: 0.66 mm, QR square 5 mm.
- Bar widths are whole dots of a 300 dpi printer where that fits.
- Empty margins in bar widths, left and right: EAN-13 11 and 7, UPC-A 9 and 9, Code 128 10 and 10, QR 4 on all sides.
- The missing check digit is added (12 digits for EAN-13, 11 for UPC-A). Otherwise it is checked. Problems are a `BarcodeProblem`, not an exception.
- All 4 kinds were read back at 300 dpi from every test PDF, also from the printed ones. With the thinnest bars, EAN-13 was read from a PDFsharp PDF and a printed one, the others from a PDFsharp PDF only.

### Reading lists (ExcelList.cs, CsvList.cs, ListOpening.cs, DroppedFiles.cs)
- Reads the first visible sheet of an .xlsx or .xlsm, or a .csv or .txt, in the background and with Cancel. Problems are a `ListProblem`, not an exception. .xls and files with a password have the same message: both are the same kind of file.
- Limits: 2,000 rows, 100 columns, 20 MB, and 100 MB unpacked for .xlsx. The unpacked size is read before the file is opened.
- `ListCell.Text` is what Excel shows, but with all digits. `ListCell.GetBarcode` gives the value for a barcode. Prices are never changed.
- Dates in the short and long format of Windows are written with the format of the region. ClosedXML would put the month first.
- 12 digits for an EAN-13 and 11 for a UPC-A give `DigitsMissing`, also as text: a lost zero and a missing check digit look the same. In "Type it" the check digit is still added.
- If the cell has a number format such as 0000000000000, Excel shows the zeros, so they are used.
- 16 digits or more as a number, and text such as 8.9E+12, give `DigitsLost`: Excel keeps only 15.
- CSV: UTF-8 and UTF-16 with and without BOM, else the Windows encoding of the region. Tab, semicolon or comma is found by itself. Quotes, line breaks in them, `sep=;` and `="0123"` are read. Everything stays text.
- A file that is open in Excel can be read as it was last saved. Only a file that is fully locked gives `CannotOpen`. Tested with file locks: Excel is not on the test PC.
- `Task.Run` gets the token too. Without it, Cancel put an error into the crash log.

### List page (RowsView, ListRowView, LabelList.cs, ListPlan.cs, SourceSwitch)
- `LabelSource` says whether the labels are typed or come from a list. The list stays while the user is in "Type it".
- A `ListSlot` is a place on the label with a drop-down. The address has four, "First line" to "Fourth line", one below the other; empty cells are skipped.
- Columns are found by the headings in `LabelList.HeadingsFor`, never one twice. Two columns with the same heading are left empty. What the app has found is looked for again for another design, what the user has chosen stays.
- "OFFER" and "Before" always come from "Type it". Other words typed there can be chosen in the drop-down with "On all labels: ..."; a line below the table names them.
- The type of the barcode changes by itself only if no row is right with the one that is set.
- `LabelList.Check` makes all labels in the background, in parts of 150 ms. Next is off until all are checked.
- Blocked: a barcode with missing or lost digits, a wrong one, one that doesn't fit, and a row with nothing. Too long, missing letters and an error in Excel are off, but the user can tick them. "Tick all" doesn't tick rows with a problem.
- "Open again" finds columns by heading, and ticks by the same row, then by barcode or name, then by place.
- `ShowList` empties the table before the columns change. The rows on the screen have the cells of the list before, and the app crashed when the new one had fewer columns.
- `ForgetRows` lets the rows on the screen go before the table gets others. Before M7 they were all kept: about 45 MB more with each list of 100.
- "Change the look" opens the Look panel of the Edit step for all rows, with Previous row and Next row.

### Store packaging (M8)
| What | Value |
|-|-|
| Identity Name | `9643LATHEEF.LabelMakerProAddressBarcodePriceTags` |
| Publisher | `CN=7D2BD755-42F6-4E53-B00B-430833949574` |
| Publisher name | NovaCore Labs |
| Name in the Store | Label Maker Pro (long dash) Address, Barcode & Price Tags |
| Name in Windows | Label Maker Pro |
| Package family name | `9643LATHEEF.LabelMakerProAddressBarcodePriceTags_205d87pq42dp8` |
| Store ID | `9NJLMC5JV75G` |

- These values are from Partner Center. Never change them. The name in the Store has a long dash and `&amp;` in the XML, so the manifest must stay UTF-8.
- The only capability is `runFullTrust`, which every packaged desktop app needs. The template's `systemAIModels` and `PhoneIdentity` are gone.
- Build the upload package in PowerShell, in the folder with LabelMakerPro.csproj:

```
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" LabelMakerPro.csproj /restore /t:Rebuild /p:Configuration=Release /p:Platform=x64 /p:GenerateAppxPackageOnBuild=true /p:UapAppxPackageBuildMode=StoreUpload /p:AppxBundle=Never /p:AppxPackageSigningEnabled=false "/p:AppxPackageDir=$PWD\AppPackages\" /nr:false
```

- Upload `LabelMakerPro\AppPackages\LabelMakerPro_<version>_x64.msixupload` (git-ignored). The `_Test` folder beside it is not for the Store.
- It is not signed: the Store signs it. Never make or install a certificate for it.
- **Raise the version for an update:** `Version` in Package.appxmanifest, 1.0.1.0 after 1.0.0.0, and so on. The last number stays 0: the Store uses it. Settings shows the version of the package by itself.
- The package needs the Windows App Runtime 2.7.2, which is a package of its own. .NET is in the package.
- Left out: the AI and machine learning parts of the Windows App SDK (three `ExcludeAssets` lines in the csproj). Their versions are those that Microsoft.WindowsAppSDK 2.7.2 asks for: change them together with it.
- `PathMap` in the csproj: otherwise the .dll has the path of the project in it, with the Windows user name.
- No symbols file: `AppxSymbolPackageEnabled` and `MsPdbCmfExeFullpath` in the csproj. Making one needs mspdbcmf.exe from the C++ tools.
- Test the package without a certificate: unzip the .msixupload and the .msix in it to a temp folder, give AppxManifest.xml another Identity Name, and register it. For the certification kit the name stays.
- **Certification kit:** passed on 26 December 2026 with version 10.0.26100.9457 of the kit, package 1.0.0.0. All required tests passed. Of the optional ones only "Blocked executables" failed: it names files of .NET, the Windows App SDK and the Open XML SDK, and LabelMakerPro.exe, which is the small start program that .NET makes. Our own code is in LabelMakerPro.dll, which is not named.
- To run it again: register the unzipped package, then in one administrator prompt `appcert.exe reset` and `appcert.exe test -packagefullname <full name> -reportoutputpath <folder>\report.xml`. The user clicks Yes. Run it again after every new build for the Store.

### App icon (M8)
- The images are in `Assets`: `AppIcon.ico` (.exe, window, taskbar), and the PNG files for Start, taskbar, tile, splash screen and Store. The csproj takes `Assets\*.png`, so a new PNG needs no change there. The manifest names them without scale. Nothing uses `AppIcon.png` yet.
- **Replace the icon:** put files with the same names over the old ones and build again. Keep each below 204,800 bytes.
- In the small sizes the label on the icon has fewer bars or none.
- The small mark in the title bar is drawn in MainWindow.xaml and is not one of these files.
- Background of the tile: transparent. Splash screen: #F3F5F9, the light `BackgroundBrush` in Theme.xaml.

### Command-line builds
In PowerShell, in the folder with LabelMakerPro.csproj:

```
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" LabelMakerPro.csproj /restore /t:Rebuild /p:Configuration=Release /p:Platform=x64 /nr:false
```

- To test it packaged: register `bin\x64\<configuration>\net10.0-windows10.0.26100.0\win-x64\AppxManifest.xml` with `Add-AppxPackage -Register`, start it, and remove the package afterwards. This is not a signed .msix.
- This build does not copy `Assets` to `win-x64`. Copy the folder there before the start.
- Removing the package deletes its LocalState. Check first that no copy that the user works with is installed: it has the same identity. If there is one, build a copy of the project in a temp folder, with another Identity Name in its manifest, and test that.

## Safe-testing rules
- No real drag and drop on the desktop.
- No real print jobs to a physical printer.
- Test files go to a temp folder, never into the user's folders or `promo/`.
- Close every test copy and leftover process, and remove the test package. Only close what the test started.
- Light tests only.
- Temporary test code is removed completely before the commit.

## Test list
Every milestone:
- [ ] Debug and Release x64 build with 0 warnings and 0 errors.
- [ ] Debug copy and Release packaged copy open with the title "Label Maker Pro" and close cleanly.
- [ ] No crash.log appears after a normal open and close.
- [ ] No test process, test package or test code is left.

When the window, theme, settings or Sheet step change, in the Release packaged copy:
- [ ] Every sheet in both lists: the preview has the right number, across and down.
- [ ] Calculated: no sheet goes over the edge of its page or has overlapping labels.
- [ ] Search: 21, 63.5, "63,5 x 38,1", 12, 77 (nothing found), and the X.
- [ ] Own size: save, change, delete (Cancel, then Delete), letters, empty, minus, comma, 2 1/2, too wide, too high, Centre on the page, units back and forth, Next without Save.
- [ ] After a restart: sheet, theme, units, size and place of the window. Also with a place that is off the screen.
- [ ] A damaged settings.json: the app starts and settings.damaged.json is there.
- [ ] Light, dark and Same as Windows. The smallest window (900 x 600) and a large one.
- [ ] The whole Sheet step by keyboard only: Tab, arrows, Space, Enter, Esc.
- [ ] High contrast, also a dialog and a print; text size 150 and 200 %; scale 125 and 150 %, each with many widths of the window (no empty column beside the cards). Write down the settings of Windows first and put them back.
- [ ] Names and roles of all controls, and the spoken messages, with UI Automation. By the user: Narrator.

When the designs, `LabelLayout`, `LabelStack`, `LabelFont` or the page code change:
- [ ] Calculated: every design on every sheet with no, short, normal, very long and accented words, every kind of barcode, and tiny own sizes. Nothing outside the label or nearer than 1.95 mm to its edge, no overlap, no exception, and the printed items at the same places as in the preview.
- [ ] The preview, the printed page and the PDF of the sheet of 21 within 0.3 mm. All barcodes read back at 300 dpi.
- [ ] Every design filled in: light, dark, 900 x 600 and large.
- [ ] Barcode messages: too short, last digit added, correct, wrong last digit, letters, too long, does not fit.
- [ ] Words stay after Back and after another design.
- [ ] Design and Edit by keyboard only.
- [ ] Every control of the Look panel; clicking words, the coloured part and the ring; the looks after Back and another design; original look and its undo.
- [ ] Pictures: PNG, JPG, BMP, a phone picture, transparent parts, very large, damaged, wrong kind, two files. Drop with `DropAsync` only. No copy is left in `LocalState\Pictures` after Remove, New label and a restart.
- [ ] Hindi, Telugu, Chinese, Japanese, Arabic, Russian and Greek in all three views, and a letter that no font has.
- [ ] The scroll bars show right after the window gets smaller.

When the Print step, `SheetPrinter`, `PdfFile` or the page code change:
- [ ] Print and Save as PDF: A4 21, A4 8, a round sheet, Letter 30; from label 1 and 5; 1 label, a full sheet, 40 labels. Edges within 0.3 mm, barcodes read back, nothing on used places.
- [ ] Moves of two sheets, also after a restart, and in the test page.
- [ ] Count: empty, 0, letters, 2.5, 2001, 2,000. Moves: empty, letters, 11, -10.5, "0,5".
- [ ] No stripes, "Used", examples or picture placeholder in a print or PDF.
- [ ] 2,000 labels with a picture: time, file size, Cancel.
- [ ] Print window: another paper, Landscape, "Let the app change..." off (turn it on again and print once), Cancel.
- [ ] A PDF that is open elsewhere, and one that must not be replaced: the old file stays and no .tmp is left.
- [ ] Show in folder, and `FinishedJobs` in settings.json without the test pages.
- [ ] Keyboard only: the preview with the arrows, page buttons, and where the focus is after printing and saving.
- [ ] The line about the side of the paper: offer tag on A4 8 yes; plain address on A4 8 and offer tag on A4 21 no.
- [ ] All four buttons at the bottom fit at 900 x 600, also with 2,000 labels.
- [ ] The reminder before Print, Save as PDF and both ways of the test page: Continue, Cancel, Esc, "Don't show this again", the switch in Settings, a restart, never together with the rating card.

When `PrintSize`, `PutOn` or a `PageItem` changes:
- [ ] A line of 97 mm: the PDFs of A4 8, 21, 65 and US Letter 30 and their test pages, drawn at 97 % around the middle. Edges within 0.3 mm, the line 100 mm, barcodes read back. Also moved 2.0 right and 1.0 up, and printed.
- [ ] Correction off: the PDFs are the same as before, except dates and ids.
- [ ] Empty, letters, 84.9, 110.1, a comma, 99.8, 100.2, 85 (more than the app can correct). A second correction, Turn off, Turn on again, a restart.

When saved labels, My labels or anything in `LabelFile` changes, in the Release packaged copy:
- [ ] All ten designs, each with a changed look, one with a picture, one in Telugu, one on an own size that is deleted afterwards. After a restart each has the same page items and the same PDF (without its dates and ids), and nothing is unsaved.
- [ ] A label file from the version before opens.
- [ ] Save, open, change, save again, rename, copy, delete (Cancel first), search by name, words, barcode and in Telugu.
- [ ] Two labels with one picture: change it in one, delete the other, restart.
- [ ] Unsaved work: Save, Don't save, Cancel and Esc for New label, opening another label and closing; Save and then Cancel at the name; closing twice, and over another dialog.
- [ ] Damaged files (cut off, empty, null, a list, wrong sheet, unknown design, no name, only zeros), a newer version, a missing and a damaged picture, a file that can't be written.
- [ ] 100 labels: time to open, scrolling, search, small and large window.
- [ ] Keyboard only.

When lists change, in the Release packaged copy with made-up lists:
- [ ] 1, 8, 100, 2,000 and 2,001 rows, .xlsx and .csv in all encodings, no headings, empty rows and columns, formulas, dates, currency signs, Hindi, Telugu, Arabic and Chinese.
- [ ] Barcodes: text, number, zero lost, 8.9E+12, 16 digits, wrong last digit, empty.
- [ ] 8 and 100 rows, 3 copies, rows left out, a half-used sheet: every label has the values of its own row, in the PDF and printed.
- [ ] Lists with more and fewer columns and other designs after each other. The app crashed there once.
- [ ] Damaged, locked, empty, too large, password and .xls. Cancel. Drop with `DropAsync` only.
- [ ] Open again with changed, new and missing rows and columns.
- [ ] Save, restart, open and print without the Excel file. No path in the label file, no list contents in crash.log.
- [ ] Two saved labels with other numbers of labels, outlines on, one after the other: each has its own number.
- [ ] Keyboard only: drop-downs, arrows in the table, Space for the tick.
- [ ] Open a list of 100 sixteen times in one run: the memory stops growing. One click on a tick changes it once, also after "Show only these rows".

When the rating card changes, with a changed clock and without the real Store and email app:
- [ ] Not after 1 and 2 jobs, 2 seconds after the third. Not after 9 more jobs, not before 14 days, not a fourth time.
- [ ] All four buttons and Esc. "Maybe later" has the focus.
- [ ] Not after Cancel, an error or a test page, over a dialog, in another step or in Settings, or while the user goes on. It waits while another window is in front.
- [ ] With and without animation, light, dark, 900 x 600.

To test from outside without code in the app: UI Automation in PowerShell. The x:Name of a control is its AutomationId, except for the boxes of My own size, which are found by their name ("Label width, in millimetres"). Take pictures with PrintWindow and flag 2.

When CrashLog.cs changes, in the Release packaged copy with temporary test errors:
- [ ] Errors from async, a timer, `RunLater` and another thread are logged, the message is shown and the app closes.
- [ ] No quoted text, path, file name or user name is in the log.
- [ ] A log that is too large loses its oldest entries only.
