# OutLier

Cursor artwork by **5h10**, credited in the supplied OutLier scheme from VSTHEMES. The supplied archive did not include a clear redistribution or commercial license. Confirm permission or replace the artwork before public distribution.

[OutLier.zip](OutLier.zip) contains the original 32 × 32 variants converted to straight RGBA for OpenTK. Each entry is named after a WindowCursor value. Each frame stores the hotspot X and Y as two bytes, then 4096 bytes of top-down RGBA. Busy and Working each contain 55 frames at the original 2/60 second interval. The other 19 entries each contain one frame.

The desktop library embeds only cursor data. It does not install a system theme or change the Windows registry.
