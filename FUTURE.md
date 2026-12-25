# Future

## Ideas
- Label-roll printers.
- Moving items freely on the label.
- Automatic numbering.
- More designs.

## For the packaging milestone
- Store identity and publisher values in Package.appxmanifest.
- The template asks for the capability `systemAIModels`. The app doesn't use it: take it out.
- Own icons instead of the template's.

## Known risks
- **Label text in the crash log:** the message of an error is logged after a filter. The filter removes text in quotes, paths and file names, but can't recognize other label text. Check the messages of ZXing.Net and ClosedXML when they are added, and use `withMessage: false` there.
- **PDFsharp stays at 6.2.4**, so it gets no fixes from later versions.
- **Exact package versions** don't update by themselves. Look for security fixes before each release.
- **Trimming and AOT are off**, so the package is larger.
- **Only x64 is tested.** x86 and ARM64 are in the project but never built.
- **Printers differ** in margins and scaling, so labels can be printed a little out of place. Real printing has to be tested by the user.
