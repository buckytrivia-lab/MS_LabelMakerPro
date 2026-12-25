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
- `dotnet list package --vulnerable --include-transitive` found nothing on 25 December 2026.
- The csproj leaves out the parts of PDFsharp that the app does not use. Two of them have fonts inside.

### App name
- `Messages.AppName` sets the window title and the title bar. Package.appxmanifest has the same name in DisplayName (twice) and Description.
- The identity in Package.appxmanifest is still the one from the template. The Store values come in the packaging milestone.

### Crash log (CrashLog.cs, adapted from PDFMergeSplit)
- Packaged: `%LOCALAPPDATA%\Packages\<package family name>\LocalState\crash.log`. Not packaged: `%LOCALAPPDATA%\LabelMakerPro\crash.log`. Removing the app package also deletes the log.
- An entry has: time, app version, Windows version, context, exception type, code, message and stack trace, also of inner exceptions.
- App.xaml.cs calls `CrashLog.Start(this)` before anything else.
- Crashes on the UI thread, in async methods, timers, `RunLater` and other threads are logged, then a message is shown and the app closes with exit code 1. Before the window is there it closes without a message. Errors in tasks that nobody waited for are only logged.
- Privacy filter (`RemovePrivate`): text in quotes, paths, file names and the Windows user name become `<removed>`. Add the extension to `PathPattern` when the app gets a new file type. PDFMergeSplit never logs the message; here it is logged after the filter.
- The filter can't recognize label text that a message has without quotes. Use `withMessage: false` there.
- Above 100,000 bytes the oldest entries are dropped and about the newest 50,000 characters are kept, in whole entries.
- It can't see crashes inside WinUI itself. Look in the Windows event log too (Application Error).

### Label sheets (LabelSheet.cs)
All in millimetres, from the top left corner of the paper. Label 1 is at the top left, label 2 is to the right of it.

| | A4, 21 labels | A4, 8 labels | US Letter, 30 labels |
|-|-|-|-|
| Page | 210 x 297 | 210 x 297 | 215.9 x 279.4 |
| Columns x rows | 3 x 7 | 2 x 4 | 3 x 10 |
| Label | 63.5 x 38.1 | 99.1 x 67.7 | 66.675 x 25.4 |
| Left and top margin | 7.25 and 15.15 | 4.65 and 13.1 | 4.7625 and 12.7 |
| Step across and down | 66.0 and 38.1 | 101.6 and 67.7 | 69.85 and 25.4 |
| Corner radius (our guess, only for the drawing) | 1.5 | 1.5 | 1.5 |

- `GetLabel(number, moveRight, moveDown)` gives the place. The corrections can be negative.

### Pages: one drawing, two outputs
- `PageDrawing` says what is on a page, in millimetres. `PdfPages` makes the PDF from it and `XamlPage` the printed page. Add new kinds of content to both.
- Text is Segoe UI from the Windows fonts folder, in both. PDFsharp finds no fonts by itself, so PdfPages has its own font resolver.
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
- It uses the paper size and direction that the app asks for, but doesn't show the paper size at the start.
- "Let the app change my printing preferences" is on by default. If the user turns it off, the paper is the printer's own (Letter on the test PC), also for an A4 sheet. Then `PrintOutcome.IsPaperRight` is false. The next time the window opens, the box is on again.
- With Microsoft Print to PDF, PageSize and ImageableRect are the same: the whole paper. Real printers have margins that they can't reach.
- "Sent" means that Windows took the pages, not that the paper came out.

### Measured (Release packaged copy, 600 dpi, limit 0.3 mm)
Paper size, 4 crosses near the page corners, the 100 mm line and all 4 edges of 7 labels on each sheet (all 8 on the sheet of 8, with marks 3 mm inside them). "A4" is the sheet of 21:

| | Largest difference |
|-|-|
| PDF, A4 / Letter | 0.004 / 0.002 mm |
| PDF moved 2.0 right and 1.0 up, A4 / Letter | 0.007 / 0.004 mm |
| Printed with A, A4 / Letter | 0.004 / 0.008 mm |
| Printed with A, A4 moved 2.0 right and 1.0 up | 0.007 mm |
| A4 with 8 labels, PDF / printed with A | 0.008 / 0.008 mm |
| Printed with B, A4 / Letter | 0.041 / 0.041 mm |

This is without a real printer. Paper feeding adds its own error.

### Barcodes (Barcode.cs)
- ZXing.Net only gives the pattern. The bars are drawn as shapes.
- Thinnest bar: EAN-13 and UPC-A 0.264 mm, Code 128 0.25 mm, QR square 0.4 mm. Bars are at least 10 mm high. If that doesn't fit, the result is `DoesNotFit` and nothing is drawn.
- Bar widths are whole dots of a 300 dpi printer where that fits.
- Empty margins in bar widths, left and right: EAN-13 11 and 7, UPC-A 9 and 9, Code 128 10 and 10, QR 4 on all sides.
- The missing check digit is added (12 digits for EAN-13, 11 for UPC-A). Otherwise it is checked. Problems are a `BarcodeProblem`, not an exception.
- All 4 kinds were read back at 300 dpi from every test PDF, also from the printed ones. With the thinnest bars, EAN-13 was read from a PDFsharp PDF and a printed one, the others from a PDFsharp PDF only.

### Excel lists (ExcelList.cs)
- Reads the first visible sheet of an .xlsx in the background. Problems are a `ListProblem`, not an exception.
- `ListCell.Text` is what Excel shows, but with all digits. `ListCell.GetBarcode` gives the value for a barcode.
- A barcode that is a number and too short gives `DigitsMissing`. That includes an EAN-13 of 12 digits: a lost zero and a missing check digit look the same. As text, 12 digits get their check digit.
- If the cell has a number format such as 0000000000000, Excel shows the zeros, so they are used.
- 16 digits or more as a number give `DigitsLost`: Excel keeps only 15.
- A file that is open in Excel can be read as it was last saved. Only a file that is fully locked gives `CannotOpen`. Tested with file locks: Excel is not on the test PC.

### Command-line builds
In PowerShell, in the folder with LabelMakerPro.csproj:

```
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" LabelMakerPro.csproj /restore /t:Rebuild /p:Configuration=Release /p:Platform=x64 /nr:false
```

- To test it packaged: register `bin\x64\<configuration>\net10.0-windows10.0.26100.0\win-x64\AppxManifest.xml` with `Add-AppxPackage -Register`, start it, and remove the package afterwards. This is not a signed .msix.
- This build does not copy `Assets` to `win-x64`. Copy the folder there before the start.
- Removing the package deletes its LocalState. Check first that no copy that the user works with is installed: it has the same identity.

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

When CrashLog.cs changes, in the Release packaged copy with temporary test errors:
- [ ] Errors from async, a timer, `RunLater` and another thread are logged, the message is shown and the app closes.
- [ ] No quoted text, path, file name or user name is in the log.
- [ ] A log that is too large loses its oldest entries only.
