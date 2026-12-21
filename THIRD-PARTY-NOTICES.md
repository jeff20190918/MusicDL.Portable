# Third-party notices

This file identifies third-party components included in the source tree or fetched by the portable build. Each component remains under its own license. The project's own files are covered by the root `LICENSE`, except where a component-specific license is identified below.

## musicdl

The vendored source in `engine/vendor/musicdl` includes its original package metadata and is identified as musicdl 2.14.2 under PolyForm Noncommercial License 1.0.0. Its included license is `engine/vendor/LICENSE`. The vendored package metadata lists author Zhenchao Jin and copyright 2018–2030, while the current upstream repository's license attributes copyright 2018–2026 to CharlesPikachu. These notices are preserved as found. Verify provenance and the permission scope for this derivative with the rights holder before publishing a release.

Upstream repository and license: <https://github.com/CharlesPikachu/musicdl>.

## Python runtime

The portable build downloads the official 64-bit embedded Python 3.13.17 distribution from Python.org. Its license text is included at `engine/licenses/python-runtime/LICENSE.txt`.

## Python packages

The build installs dependencies from `engine/vendor/requirements.txt` and `engine/requirements-portable.txt`. A snapshot of the exact 52 package versions in the locally prepared runtime, their declared licenses, and license/notice files copied from installed distribution metadata is included in `engine/licenses/PYTHON-DEPENDENCIES.md` and `engine/licenses/python-packages/`. These version ranges can resolve differently in a later build, so regenerate and review the inventory for each binary release.

The installed PyAV package is 17.1.0 and reports FFmpeg 8.1.1. Its Windows wheel includes FFmpeg shared libraries, including x264 and x265 DLLs. PyAV's source package metadata says BSD-3-Clause, but the bundled FFmpeg build has separate licensing terms. The exact wheel's corresponding source, patches, complete notices, and redistribution compliance have not been independently verified for this project. Treat this as an outstanding binary-release review item. PyAV documentation confirms its binary wheels bundle FFmpeg: <https://github.com/PyAV-Org/PyAV>.

Some installed packages declare GPL licenses, including Mutagen, PyWidevine, and Unidecode. Their license files are included in the Python package license bundle. Review their use and corresponding source obligations before redistributing a portable binary.

## imageio-ffmpeg and FFmpeg executable

The wrapper is imageio-ffmpeg 0.8.2 under BSD-2-Clause. Its bundled FFmpeg executable is version 9.0.2, Gyan.dev essentials build, and reports `--enable-gpl --enable-version3`; the executable is licensed under GPL-3.0-or-later. The GPL text is included at `engine/licenses/COPYING.GPLv3`. Its SHA-256 and build configuration are recorded in `engine/licenses/FFmpeg-BINARY-NOTICE.txt` and `engine/licenses/FFmpeg-BUILD.txt`.

Source references: <https://github.com/GyanD/codexffmpeg/releases/tag/9.0.2> and <https://github.com/FFmpeg/FFmpeg/commit/74e4393595>. The GPL-enabled PyAV libraries are separate from this executable and require their own exact source and build correspondence review.

## NAudio

NAudio 3.3.0 is distributed under the MIT License. Upstream: <https://github.com/naudio/NAudio>.

Copyright (c) 2008–2026 Mark Heath

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
