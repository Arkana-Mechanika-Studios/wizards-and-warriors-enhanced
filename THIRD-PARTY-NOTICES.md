# Third-party notices

Deep7 is free software under the GNU General Public License, version 3 or (at your option) any later version
(`LICENSE`; SPDX `GPL-3.0-or-later`). It contains no game data and no code of the original game: a player needs their own copy of
Wizards & Warriors (1997), for example the GOG release.

## Dependencies and their licences

Every package is restored by `dotnet restore` from nuget.org; no third-party binary is kept in the repository. A licence is
compatible when code under it may be combined with GPL-3 code and the whole distributed under GPL-3.

| Dependency | Version | Used by | In the release package | Licence | GPL-3 compatible |
|---|---|---|---|---|---|
| NLayer (MPEG audio decoder) | 3.0.1 | `rewrite/src/WW.Host.Sdl` (the music) | yes, `NLayer.dll` | MIT | yes (permissive; notice kept below) |
| LiteNetLib (reliable UDP) | 2.1.5 | `rewrite/src/WW.Net` (the multiplayer's network; loaded only by a session's command options until the menu's entry) | yes, `LiteNetLib.dll` | MIT | yes (permissive; notice kept below) |
| ppy.SDL3-CS (C# bindings of SDL3) | 2026.1002.1 | `rewrite/src/WW.Host.Sdl` (window, input, sound, GPU) | yes, `SDL3-CS.dll` | MIT | yes (permissive) |
| SDL3 (native library, brought by ppy.SDL3-CS) | as packaged in ppy.SDL3-CS 2026.1002.1 | `rewrite/src/WW.Host.Sdl` | yes, `SDL3.dll` | zlib | yes (permissive) |
| SDL3 for Linux x64 (native library, built by `rewrite/packaging/build_sdl3.sh`) | 3.5.0, libsdl-org/SDL commit ea7a2dabfd1ab6b0a5720568ffd207f5825e47f1 (the source of the Windows `SDL3.dll` above) | `rewrite/src/WW.Host.Sdl` on Linux | yes, `libSDL3.so.0` in the Linux release | zlib | yes (permissive) |
| .NET 10 runtime (self-contained package only) | the SDK's runtime, `global.json` | the program | yes, the runtime's files | MIT (.NET Foundation; its own `THIRD-PARTY-NOTICES.TXT` lists the parts it carries) | yes (permissive) |
| OpenDeep6SDK (format knowledge, reader layouts) | 2026 | `rewrite/src/WW.Content` readers | adapted logic only | MIT | yes (notice kept below) |
| StbTrueTypeSharp (C# port of stb_truetype) | 1.26.12 | `rewrite/src/WW.Launcher` (the launcher's TrueType text) | yes, `StbTrueTypeSharp.dll` | public domain or MIT, as stb_truetype (see below) | yes (permissive) |
| EB Garamond 12, EB Garamond (fonts) | the files of `rewrite/src/WW.Launcher/Resources` | the launcher's text | embedded in the launcher | SIL Open Font License 1.1 (below) | yes (a font's licence does not reach the program that draws with it) |
| EB Garamond Bold, SemiBold, Medium (fonts) | upstream statics, commit 106a4a6d of 2026-03-27 | the game's HD interface text (`display.text` `"hd"`; `rewrite/src/WW.Host.Common/Ui/Text/hd-fonts.json`), drawn through StbTrueTypeSharp | embedded in the launcher's assembly, read by the game | SIL Open Font License 1.1 (below) | yes (as above) |
| Cinzel Bold (font) | 2.000 | the launcher's title and tabs | embedded in the launcher | SIL Open Font License 1.1 (below) | yes (as above) |
| AMD FidelityFX Super Resolution 1 (`ffx_fsr1.h`) | v1.20210629 | `rewrite/src/WW.Host.Sdl/Shaders/fsr.hlsl` (the interface's "fsr" scaling) | yes, compiled into `WW.Host.Sdl.dll` | MIT | yes (permissive; notice kept below) |
| Linguini.Bundle, Linguini.Syntax, Linguini.Shared (Project Fluent) | 0.11.0, 0.10.2, 0.10.1 | `rewrite/src/WW.Localization` (the language packs' `.ftl` files) | yes, packed into the program | MIT OR Apache-2.0, used under MIT (below) | yes (permissive) |
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent (and what they bring: Avalonia.Skia, Avalonia.Win32, Avalonia.X11, Avalonia.Native, Avalonia.FreeDesktop, Avalonia.Remote.Protocol) | 11.3.23 | `rewrite/src/WW.Workshop` (the Deep7 Workshop's window) | in the Workshop's own download only, packed into its program | MIT (below) | yes (permissive) |
| SkiaSharp, HarfBuzzSharp (with their native libraries) | 2.88.9, 8.3.1.1 | the Workshop, through Avalonia (drawing, text shaping) | in the Workshop's download only | MIT | yes (permissive) |
| MicroCom.Runtime, Tmds.DBus.Protocol | 0.11.0, 0.21.3 | the Workshop, through Avalonia (Windows' COM, Linux's desktop bus) | in the Workshop's download only | MIT | yes (permissive) |
| Avalonia.Angle.Windows.Natives (ANGLE) | 2.1.25547.20250602 | the Workshop on Windows, through Avalonia (OpenGL over Direct3D) | in the Workshop's Windows download only | BSD-3-Clause (below) | yes (permissive) |
| Avalonia.BuildServices | 11.3.2 | a build step Avalonia brings | no | MIT | yes |
| Avalonia.Headless | 11.3.23 | tests only (the Workshop's window without a screen) | no | MIT | yes |
| Avalonia.AvaloniaEdit (AvaloniaEdit, a port of AvalonEdit) | 11.3.0 | the Workshop's translation box (its coloured codes, which typing never breaks) | in the Workshop's download only, packed into its program | MIT (below) | yes (permissive) |
| Inter Regular, Medium, SemiBold, Bold (fonts) | 4.1 | the Workshop's words (`rewrite/src/WW.Workshop/Assets/Fonts`) | embedded in the Workshop; its licence `OFL-Inter.txt` beside it | SIL Open Font License 1.1 (below) | yes (a font's licence does not reach the program that draws with it) |
| Cinzel Bold (font), the launcher's file | 2.000 | the Workshop's start-page title too | embedded in the Workshop; its licence `OFL-Cinzel.txt` beside it | SIL Open Font License 1.1 (below) | yes (as above) |
| Lucide (icon outlines) | as in Darklands Restoration's Workshop | the Workshop's line icons (`rewrite/src/WW.Workshop/WorkshopIcons.cs`) | drawn by the Workshop's code | ISC (below) | yes (permissive) |
| xunit, xunit.assert | 2.9.3 | tests only | no | Apache-2.0 | yes (Apache-2.0 is compatible with GPL-3, not with GPL-2) |
| xunit.runner.visualstudio | 3.1.4 | tests only | no | Apache-2.0 | yes |
| Microsoft.NET.Test.Sdk | 17.14.1 | tests only | no | MIT | yes |
| DirectXShaderCompiler (`dxc`) v1.9.2609 | build tool | compiles `rewrite/src/WW.Host.Sdl/Shaders` to DXIL and SPIR-V at build time | no (only its output, the compiled shaders, embedded in `WW.Host.Sdl.dll`) | University of Illinois/NCSA and MIT for the compiler, Microsoft's licence terms for `dxil.dll` | not combined with the program: a build tool, whose output is not covered by its licence |

Without DirectXShaderCompiler the build uses the Windows SDK's `dxc.exe` (DXIL only) or builds without shaders and draws in software
(`BUILDING.md`).

## The program's icon

The icon (`rewrite/packaging/icon/`: the medallion of an angel and a sword, as `.ico`, `.png` files, in the executables and in the program's windows) is the
user's own artwork, not the original game's and not taken from another project. It is part of this project and under the project's licence,
GPL-3.0-or-later, like the rest of the repository. `rewrite/packaging/MakeIcons.cs` makes the sizes from the artist's picture.

## Code reused from the Darklands Restoration project

The launcher (`rewrite/src/WW.Launcher`, including its drawing code, and its SDL host files), the Deep7 Workshop (`rewrite/src/WW.Workshop` and
`rewrite/src/WW.Workshop.Text`, from Darklands Restoration's `Darklands.Workshop` and `Darklands.Workshop.Text`) and two test files are adapted from the Darklands Restoration project, which is the same author's own work (Arkana Mechanika Studios) and
licensed GPL-3.0-or-later there, the same licence as here: `rewrite/tests/WW.Architecture.Tests/Dependencies.cs` (the IL scanner of member and
type uses) and `rewrite/tests/WW.Architecture.Tests/ArchitectureRulesTests.cs` (the "known exceptions only shrink" check, the I/O and clock rule) among the tests.
`PROVENANCE.md` lists each copied file and what was changed.

## Avalonia (the Deep7 Workshop)

The Deep7 Workshop (`rewrite/src/WW.Workshop`, a download of its own beside the game, not the game) is built on Avalonia 11.3 (`Avalonia`,
`Avalonia.Desktop`, `Avalonia.Themes.Fluent`), as Darklands Restoration's Workshop is, under the MIT License: Copyright (c) AvaloniaUI OÜ and
the Avalonia contributors, https://github.com/AvaloniaUI/Avalonia. Avalonia brings SkiaSharp (Copyright (c) 2015-2016 Xamarin, Inc., Copyright
(c) 2017-2018 Microsoft Corporation, https://github.com/mono/SkiaSharp) and HarfBuzzSharp (the same project), MicroCom.Runtime
(https://github.com/kekekeks/MicroCom) and Tmds.DBus.Protocol (https://github.com/tmds/Tmds.DBus), all under the MIT License, whose text
follows. No source of them is in the repository; the packages are restored by `dotnet build`. The game itself never loads any of them.

```text
Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
documentation files (the "Software"), to deal in the Software without restriction, including without limitation the
rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit
persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the
Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE
WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

On Windows the Workshop carries ANGLE (`Avalonia.Angle.Windows.Natives`, its `libEGL` and `libGLESv2`), under this licence (the package's
`LICENSE`, verbatim):

```text
Copyright 2018 The ANGLE Project Authors.
All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions
are met:

    Redistributions of source code must retain the above copyright
    notice, this list of conditions and the following disclaimer.

    Redistributions in binary form must reproduce the above
    copyright notice, this list of conditions and the following
    disclaimer in the documentation and/or other materials provided
    with the distribution.

    Neither the name of TransGaming Inc., Google Inc., 3DLabs Inc.
    Ltd., nor the names of their contributors may be used to endorse
    or promote products derived from this software without specific
    prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS
FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE
COPYRIGHT OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT,
INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING,
BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT
LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN
ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
POSSIBILITY OF SUCH DAMAGE.
```

## AvaloniaEdit, Inter and Lucide (the Deep7 Workshop)

The Workshop's translation box is built on AvaloniaEdit 11.3 (`Avalonia.AvaloniaEdit`, a port of AvalonEdit), as Darklands Restoration's is, under
the MIT License (its text is above, under Avalonia): Copyright (c) The AvaloniaUI Project; AvalonEdit Copyright (c) AlphaSierraPapa for the SharpDevelop
Team. https://github.com/AvaloniaUI/AvaloniaEdit. No source of it is in the repository; the package is restored by `dotnet build`. The game never loads it.

The Workshop draws its words with Inter 4.1 by Rasmus Andersson (https://rsms.me/inter, https://github.com/rsms/inter), unmodified: the static fonts
`rewrite/src/WW.Workshop/Assets/Fonts/Inter-Regular.ttf`, `Inter-Medium.ttf`, `Inter-SemiBold.ttf` and `Inter-Bold.ttf` of the release (`extras/ttf/`),
copied from Darklands Restoration's Workshop. Copyright (c) 2016 The Inter Project Authors. Licensed under the SIL Open Font License, Version 1.1 (its text
is below, under the launcher's fonts): they may be used, embedded and redistributed with any software, and may not be sold by themselves. The licence text
as Inter publishes it is `rewrite/src/WW.Workshop/Assets/Fonts/OFL-Inter.txt`, copied next to the Workshop (`OFL-Inter.txt`) in its build and download.
Its start page's title is drawn with the launcher's Cinzel Bold (below), whose licence `OFL-Cinzel.txt` goes beside the Workshop too; its banner is the
launcher's own painting (`rewrite/src/WW.Launcher/Resources/art/background.png`, the project's art, not Darklands').

The Workshop's line icons (`rewrite/src/WW.Workshop/WorkshopIcons.cs`, after Darklands Restoration's) are drawn after the Lucide icon set
(https://lucide.dev), under the ISC License: Copyright (c) for portions of Lucide are held by Cole Bemis 2013-2022 as part of Feather (MIT); all other
copyright (c) for Lucide are held by Lucide Contributors 2022.

```text
Permission to use, copy, modify, and/or distribute this software for any purpose with or without fee is hereby granted,
provided that the above copyright notice and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED
WARRANTIES OF MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY SPECIAL, DIRECT, INDIRECT, OR
CONSEQUENTIAL DAMAGES OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN ACTION OF
CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.
```

## Linguini (MIT)

The language packs' texts are Project Fluent (`.ftl`) files, read with Linguini (https://github.com/Ygg01/Linguini, NuGet packages
`Linguini.Bundle`, `Linguini.Syntax` and `Linguini.Shared`), used under the MIT License (the packages are dual-licensed MIT OR
Apache-2.0), as in the Darklands Restoration project; no Linguini source code is included in this repository. Only `rewrite/src/WW.Localization`
refers to it.

```text
Copyright 2021 Daniel Fath

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
documentation files (the "Software"), to deal in the Software without restriction, including without limitation the
rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit
persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the
Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE
WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

## StbTrueTypeSharp (public domain or MIT)

`rewrite/src/WW.Launcher` draws its text with the NuGet package `StbTrueTypeSharp` 1.26.12 (https://github.com/rds1983/StbSharp), a C# port of Sean Barrett's
`stb_truetype`, which is in the public domain (or under the MIT licence, at the user's choice). It is restored by `dotnet build`; no source of it is included
here. Approved by the user on 2026-11-28, as Darklands Restoration's launcher uses it.

## Fonts of the launcher (SIL Open Font License 1.1)

The launcher draws its text with these fonts, embedded in `WW.Launcher.dll` and unmodified apart from file names; their licence texts are in
`rewrite/src/WW.Launcher/Resources/OFL-*.txt` and ship next to the launcher. The fonts are not sold by themselves and no Reserved Font Name is used for anything
else; the licence reaches the font files, not the program that draws with them.

* `EBGaramond12-Regular.ttf`: EB Garamond 12 by Georg Duffner (https://github.com/georgd/EB-Garamond). Copyright 2010-2013 Georg A. Duffner, 2013 Siva Kalyan.
* `EBGaramond-Italic.ttf`, `EBGaramond-SemiBold.ttf`: EB Garamond, the static fonts of the family's upstream (https://github.com/octaviopardo/EBGaramond12,
  `fonts/ttf/`), copied from Darklands Restoration's launcher. Copyright 2017 The EB Garamond Project Authors; 2025 Deborah Khodanovich (RCS citation glyphs).
* `EBGaramond-Bold.ttf`, `EBGaramond-Medium.ttf`: EB Garamond, the static fonts of the same upstream (https://github.com/octaviopardo/EBGaramond12,
  `fonts/ttf/`, commit 106a4a6d377987459ae5e68673a4570f13b957fb of 2026-03-27), downloaded 2026-12-06, unmodified; with `EBGaramond-SemiBold.ttf` (the same
  file as upstream's) they draw the game's HD interface text. Copyright 2017 The EB Garamond Project Authors; 2025 Deborah Khodanovich. No Reserved Font Name.
* `Cinzel-Bold.ttf`: Cinzel, version 2.000, the static font of its author's official repository (https://github.com/NDISCOVER/Cinzel, `fonts/ttf/Cinzel-Bold.ttf`,
  commit 968d2554a12aec6afb495522c29046b080ea67c6 of 2020-07-17; Google Fonts' own copy, `ofl/cinzel`, holds only the variable font, whose default weight the
  launcher's rasteriser could not change). Copyright 2020 The Cinzel Project Authors (https://github.com/NDISCOVER/Cinzel); Copyright 2012 Natanael Gama
  (www.ndiscovered.com), with Reserved Font Name "Cinzel Decorative". Downloaded 2026-11-28.

The licence of all three (Cinzel's `OFL.txt` as the author publishes it; EB Garamond's text is the same licence):

```text
-----------------------------------------------------------
SIL OPEN FONT LICENSE Version 1.1 - 26 February 2007
-----------------------------------------------------------

PREAMBLE
The goals of the Open Font License (OFL) are to stimulate worldwide
development of collaborative font projects, to support the font creation
efforts of academic and linguistic communities, and to provide a free and
open framework in which fonts may be shared and improved in partnership
with others.

The OFL allows the licensed fonts to be used, studied, modified and
redistributed freely as long as they are not sold by themselves. The
fonts, including any derivative works, can be bundled, embedded, 
redistributed and/or sold with any software provided that any reserved
names are not used by derivative works. The fonts and derivatives,
however, cannot be released under any other type of license. The
requirement for fonts to remain under this license does not apply
to any document created using the fonts or their derivatives.

DEFINITIONS
"Font Software" refers to the set of files released by the Copyright
Holder(s) under this license and clearly marked as such. This may
include source files, build scripts and documentation.

"Reserved Font Name" refers to any names specified as such after the
copyright statement(s).

"Original Version" refers to the collection of Font Software components as
distributed by the Copyright Holder(s).

"Modified Version" refers to any derivative made by adding to, deleting,
or substituting -- in part or in whole -- any of the components of the
Original Version, by changing formats or by porting the Font Software to a
new environment.

"Author" refers to any designer, engineer, programmer, technical
writer or other person who contributed to the Font Software.

PERMISSION & CONDITIONS
Permission is hereby granted, free of charge, to any person obtaining
a copy of the Font Software, to use, study, copy, merge, embed, modify,
redistribute, and sell modified and unmodified copies of the Font
Software, subject to the following conditions:

1) Neither the Font Software nor any of its individual components,
in Original or Modified Versions, may be sold by itself.

2) Original or Modified Versions of the Font Software may be bundled,
redistributed and/or sold with any software, provided that each copy
contains the above copyright notice and this license. These can be
included either as stand-alone text files, human-readable headers or
in the appropriate machine-readable metadata fields within text or
binary files as long as those fields can be easily viewed by the user.

3) No Modified Version of the Font Software may use the Reserved Font
Name(s) unless explicit written permission is granted by the corresponding
Copyright Holder. This restriction only applies to the primary font name as
presented to the users.

4) The name(s) of the Copyright Holder(s) or the Author(s) of the Font
Software shall not be used to promote, endorse or advertise any
Modified Version, except to acknowledge the contribution(s) of the
Copyright Holder(s) and the Author(s) or with their explicit written
permission.

5) The Font Software, modified or unmodified, in part or in whole,
must be distributed entirely under this license, and must not be
distributed under any other license. The requirement for fonts to
remain under this license does not apply to any document created
using the Font Software.

TERMINATION
This license becomes null and void if any of the above conditions are
not met.

DISCLAIMER
THE FONT SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO ANY WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT
OF COPYRIGHT, PATENT, TRADEMARK, OR OTHER RIGHT. IN NO EVENT SHALL THE
COPYRIGHT HOLDER BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY,
INCLUDING ANY GENERAL, SPECIAL, INDIRECT, INCIDENTAL, OR CONSEQUENTIAL
DAMAGES, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
FROM, OUT OF THE USE OR INABILITY TO USE THE FONT SOFTWARE OR FROM
OTHER DEALINGS IN THE FONT SOFTWARE.
```

## OpenDeep6SDK (MIT)

Format knowledge and reader logic in rewrite/src/WW.Content is adapted from OpenDeep6SDK, whose licence follows.

```text
MIT License

Copyright (c) 2026 ReD and OpenDeep6SDK contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

Third-party code: third_party/minimp3 is CC0 (see its LICENSE).
This project contains no game data or original game code; you need your own
copy of Wizards & Warriors (e.g. the GOG release).
```

## The interface's upscaling shader: FSR 1 (MIT)

The interface's optional upscaler (`display.uiScaling` `"fsr"`) is an HLSL port of AMD's shader. It runs on the player's graphics
card over the player's own copy of the game's pictures; no upscaled picture is made or shipped. `PROVENANCE.md` says what was changed.

**FSR 1** (`rewrite/src/WW.Host.Sdl/Shaders/fsr.hlsl`) is ported from AMD's `ffx_fsr1.h` of FidelityFX Super Resolution 1 (v1.20210629,
https://github.com/GPUOpen-Effects/FidelityFX-FSR, `ffx-fsr/ffx_fsr1.h`): the 32-bit EASU and RCAS functions.

```text
Copyright (c) 2021 Advanced Micro Devices, Inc. All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.  IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```

The "sharp" scaling (`Shaders/canvas.hlsl` `PSSharp`, `WW.Host.Common` `SharpBilinear`) is written from the definition of libretro's
`pixel-art-scaling/shaders/sharp-bilinear.slang` (Themaister, public domain; ours blends over one window pixel at any scale, where it
enlarges by the whole part of the scale first); no notice is required.

## ppy.SDL3-CS and SDL3 (MIT, zlib)

`rewrite/src/WW.Host.Sdl` uses the NuGet package `ppy.SDL3-CS` 2026.1002.1 (C# bindings, MIT licence, https://github.com/ppy/SDL3-CS), which brings the SDL3 runtime
(`SDL3.dll`, zlib licence, https://www.libsdl.org/license.php) in its `runtimes` folder. Nothing else is downloaded; no binary is committed (the package is restored by `dotnet build`).
Used for the window, input, sound and the GPU renderer. The release zip carries both `SDL3-CS.dll` and `SDL3.dll`; their licences follow, the full texts as
the authors publish them in their repositories (until 2026-12-03 this section carried texts rebuilt from the package's copyright lines).

**The Linux build of SDL3.** The Linux x64 release does not ship ppy.SDL3-CS's own Linux library: it carries
`libSDL3.so.0`, SDL 3.5.0 built by `rewrite/packaging/build_sdl3.sh` in an `ubuntu:22.04` container from SDL's source at commit
ea7a2dabfd1ab6b0a5720568ffd207f5825e47f1 of https://github.com/libsdl-org/SDL (GitHub's archive of the commit, SHA-256
fbda1736121eee66a27a2efa959fe9fd98ddda704a125326b9a64fd610d2a131). That commit is the `External/SDL` submodule of ppy.SDL3-CS at its commit
442a5a2346600f574f654e95a12d6bf4305a4732, the one ppy.SDL3-CS 2026.1002.1 builds its `SDL3.dll` from, so both releases run the same SDL
(SDL has no `release-3.5.0` tag yet). Unmodified, built as a shared library with SDL's default options (its video and sound back ends opened
at run time), stripped; no binary is committed: `package.ps1` builds it into the build folder. SDL's `LICENSE.txt` at that commit is the same
file as the one quoted below (git blob e9adee4484511b4b1730461679fed21d9b13d88e at both commits); the zlib licence asks only that the notice
stay with the source.

ppy.SDL3-CS (`LICENCE` of https://github.com/ppy/SDL3-CS, branch master at commit 442a5a2346600f574f654e95a12d6bf4305a4732, downloaded
2026-12-03 from https://raw.githubusercontent.com/ppy/SDL3-CS/master/LICENCE, verbatim):

```text
Copyright (c) 2024 ppy Pty Ltd <contact@ppy.sh>.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```

SDL3 (Simple DirectMedia Layer) 3.5.0 (`LICENSE.txt` of https://github.com/libsdl-org/SDL: the repository has no `release-3.5.0` tag yet, so the
branch main at commit 88f3e37f11c120e1fe7d2bf1cb930967a41161ad, downloaded 2026-12-03 from
https://raw.githubusercontent.com/libsdl-org/SDL/main/LICENSE.txt, verbatim; `SDL3.dll`'s version resource says 3.5.0.0, "Copyright (C) 2026 Sam Lantinga"):

```text
Copyright (C) 1997-2026 Sam Lantinga <slouken@libsdl.org>
  
This software is provided 'as-is', without any express or implied
warranty.  In no event will the authors be held liable for any damages
arising from the use of this software.

Permission is granted to anyone to use this software for any purpose,
including commercial applications, and to alter it and redistribute it
freely, subject to the following restrictions:
  
1. The origin of this software must not be misrepresented; you must not
   claim that you wrote the original software. If you use this software
   in a product, an acknowledgment in the product documentation would be
   appreciated but is not required. 
2. Altered source versions must be plainly marked as such, and must not be
   misrepresented as being the original software.
3. This notice may not be removed or altered from any source distribution.
```

## NLayer (MIT)

`rewrite/src/WW.Host.Sdl` uses the NuGet package `NLayer` 3.0.1 (a managed MPEG audio decoder, https://github.com/naudio/NLayer, commit cdd16ea) to decode the game's
music (`MUSIC/*.mp3` of the player's own copy) while it plays. It has no dependencies and brings no native code. Nothing is committed (the package is restored
by `dotnet build`). Its licence follows (the repository's LICENSE at that commit, https://raw.githubusercontent.com/naudio/NLayer/cdd16ea/LICENSE; the package
states MIT; checked complete and verbatim against that file on 2026-12-03).

```text
MIT License

Copyright (c) 2018 Mark Heath, Andrew Ward & Contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## LiteNetLib (MIT)

`rewrite/src/WW.Net` uses the NuGet package `LiteNetLib` 2.1.5 (a reliable UDP library, https://github.com/RevenantX/LiteNetLib, commit aa6d03e5) for the
multiplayer session's connections, its LAN discovery and its reliable messages. It has no dependencies and brings no native code. Nothing is committed (the
package is restored by `dotnet build`). Its licence follows (the repository's LICENSE.txt at that commit,
https://raw.githubusercontent.com/RevenantX/LiteNetLib/aa6d03e548b8d23308905431be6f2273a5c0f363/LICENSE.txt; the package states MIT; checked complete and
verbatim against that file on 2026-12-13).

```text
MIT License

Copyright (c) 2025 Ruslan Pyrch

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
