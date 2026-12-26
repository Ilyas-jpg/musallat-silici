# Musallat Silici

**Cleans the MusaLLaT USB worm and brings back hidden and deleted files.** A single, portable Windows program; free of charge. The interface is in Turkish.

**[Download](https://github.com/Ilyas-jpg/musallat-silici/releases/latest/download/MusallatSilici.exe)** (0.5 MB) · [Website](https://ilyas-jpg.github.io/musallat-silici/) · [Türkçe](README.md)

![The program scanning a USB drive, finding copies of the worm, cleaning them and restoring hidden files](belgeler/gorseller/musallat-silici.webp)

## What It Is

MusaLLaT.exe (`Worm:Win32/Autorun.AHY`, `WORM_YAHLOVER.SM`, `Win32.HLLW.Autoruner1.5215`) is a Visual Basic 6 worm that has been circulating on USB drives in Turkish schools and copy shops since around 2009. It drops a copy of itself into every folder under that folder's own name. The shortcut worms that travel with it mark documents as hidden and system, so the drive looks empty although it is full. Antivirus software removes the worm but leaves the files hidden.

This program does both halves of the job:

- **Scan and clean:** quarantines the worm, its autorun file, shortcut worms and Ramnit fragments in HTML files; repairs the Windows settings they break
- **Show hidden files:** restores files that are still hidden after another tool removed the worm
- **Recover deleted files:** reads FAT, exFAT and NTFS drives without writing to them, checks every recovered file by its format and separates sound files from partial ones
- **Undo:** every change is logged before it is made and can be reverted

It does not install anything, does not connect to the internet and collects no data.

## Please Note

This is a **simple, free program made with Claude**, not a professional security product. Give priority to an up-to-date professional antivirus and, when it matters, to a qualified security specialist: especially for infections spread across a workplace network, ransom notes, or files whose only copy is on that drive.

**Use it at your own risk.** The program has been tested extensively against data loss, but it comes without any warranty. You alone are responsible for using it; those who made, published or contributed to it cannot be held liable for any damage, data loss included. By running the program you accept this.

Corrections, suggestions and feature requests are welcome: [open an issue](https://github.com/Ilyas-jpg/musallat-silici/issues/new/choose). English is fine.

## False Positives and Verification

The executable is not code signed, so SmartScreen warns on first run. Released files are built by GitHub Actions from this source and carry a signed provenance record:

```powershell
gh attestation verify .\MusallatSilici.exe --repo Ilyas-jpg/musallat-silici
```

On the day of its release, version 1.3 was flagged by [none of the 70 engines on VirusTotal](https://www.virustotal.com/gui/file/73634162e24d7439269dc8700513defbad6e3ceff5be53f6d3f9ac2ac3378a3b). Version 1.1 was flagged by 13 of 69, because it carried the names it searches for as plain text.

If you work for an antivirus vendor: the repository contains no malware samples. Files under `test/taklit` are harmless stand-ins that only carry the author stamp the worm leaves in its version information.

## Building

Windows and the [.NET SDK](https://dotnet.microsoft.com/download) (8 or later):

```powershell
dotnet build -c Release
```

The program targets .NET Framework 4.5, which ships with Windows 8 and later. Tests: `pip install -r test/gereksinim.txt`, then `python test/calistir.py`. The documentation under [`belgeler/`](belgeler) is in Turkish, as are identifiers and comments in the code.

## Credits and License

Research, code and documentation were made with [Claude](https://claude.com) (Anthropic). Published by [İlyas Saltay](https://ilyassaltay.com).

Licensed under [GPL-3.0](LICENSE), without any warranty. The embedded typeface has its own license: [UCUNCU-TARAF.md](UCUNCU-TARAF.md).
