# Fremde Lizenzen

## QR Code generator library (Project Nayuki)

`NOOSE-Website/Services/QrCode.cs` ist eine C#-Portierung des Kerns der QR Code generator library von Project Nayuki
(https://www.nayuki.io/page/qr-code-generator-library). Sie steht unter der MIT-Lizenz:

```
Copyright (c) Project Nayuki. (MIT License)
https://www.nayuki.io/page/qr-code-generator-library

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of
the Software, and to permit persons to whom the Software is furnished to do so,
subject to the following conditions:
- The above copyright notice and this permission notice shall be included in
  all copies or substantial portions of the Software.
- The Software is provided "as is", without warranty of any kind, express or
  implied, including but not limited to the warranties of merchantability,
  fitness for a particular purpose and noninfringement. In no event shall the
  authors or copyright holders be liable for any claim, damages or other
  liability, whether in an action of contract, tort or otherwise, arising from,
  out of or in connection with the Software or the use or other dealings in the
  Software.
```

## SkiaSharp

`NOOSE-Website` bindet das NuGet-Paket SkiaSharp samt `SkiaSharp.NativeAssets.Linux.NoDependencies` ein, das die
Vorschaubilder (`NOOSE-Website/Services/Images`) verkleinert und als WebP kodiert. Es steht unter der MIT-Lizenz:

```
Copyright (c) 2015-2016 Xamarin, Inc.
Copyright (c) 2017-2018 Microsoft Corporation.

Permission is hereby granted, free of charge, to any person obtaining a copy of
this software and associated documentation files (the "Software"), to deal in
the Software without restriction, including without limitation the rights to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of
the Software, and to permit persons to whom the Software is furnished to do so,
subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR 
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS
FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER
IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN
CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

Die mitgelieferte native Bibliothek enthält außerdem Skia (BSD-3-Clause), libwebp, libjpeg-turbo, libpng, zlib,
FreeType, HarfBuzz und expat unter deren eigenen Lizenzen, aufgeführt in der `THIRD-PARTY-NOTICES.txt` des Pakets
`skiasharp.nativeassets.linux.nodependencies` (NuGet-Paketordner, Datei im Wurzelverzeichnis).

## Roboto

`NOOSE-Website/wwwroot/lib/roboto` enthält die Schriftart Roboto (Teilmenge `latin`, WOFF2), die ohne Änderung von
Google Fonts übernommen wurde (https://fonts.google.com/specimen/Roboto). Sie steht unter der Apache-Lizenz 2.0
(https://www.apache.org/licenses/LICENSE-2.0).

```
Copyright 2011 The Roboto Project Authors (https://github.com/googlefonts/roboto-3-classic)

Licensed under the Apache License, Version 2.0 (the "License");
you may not use this file except in compliance with the License.
You may obtain a copy of the License at

    http://www.apache.org/licenses/LICENSE-2.0

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
See the License for the specific language governing permissions and
limitations under the License.
```
