# Third-party notices

The [Apache License 2.0](LICENSE) covers the VoiceRinse source code.
The models, libraries and external tools below have their own licenses.

## Model weights

VoiceRinse downloads the weights separately on first use. It fetches files
from the revisions listed below and verifies their SHA-256 checksums.

### Sidon

Wataru Nakata and Yuki Saito of SaruLab released
[Sidon v0.1](https://huggingface.co/sarulab-speech/sidon-v0.1) under the
[MIT License](https://github.com/sarulab-speech/Sidon/blob/main/LICENSE).
The [OpenVoiceOS ONNX conversion at revision 289a72a](https://huggingface.co/OpenVoiceOS-Model-Exports/sidon/blob/289a72a48d9e39c4efc3cf79fb3cd05178090292/README.md)
also lists the MIT License. It uses an INT8 quantized feature extractor and
an FP32 decoder.

### VoiceFixer

Haohe Liu and contributors released the
[VoiceFixer source code](https://github.com/haoheliu/voicefixer/blob/main/LICENSE)
under the MIT License. Haohe Liu released the original
[analysis weights](https://zenodo.org/records/5600188) and
[synthesis weights](https://zenodo.org/records/5469951) under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

The [OpenVoiceOS ONNX conversion at revision aa259fa](https://huggingface.co/OpenVoiceOS-Model-Exports/voicefixer/blob/aa259fa578b9d5f4c76fda3cd967f73542b0e15b/README.md)
lists the MIT License and includes both graphs and the mel filter matrix.
If you redistribute the converted weights, retain the attribution to Haohe Liu,
link to CC BY 4.0 and state that the weights were converted to ONNX.

## Libraries

The VoiceRinse.Audio NuGet package lists its dependencies. Check the license
for the version of each dependency you use. The CLI bundles the following files.

| Component | License and notices included with the CLI |
| --- | --- |
| .NET Runtime | `DotNet-LICENSE.txt` and `DotNet-ThirdPartyNotices.txt` |
| System.Numerics.Tensors | `DotNet-LICENSE.txt` and `Tensors-ThirdPartyNotices.txt` |
| ONNX Runtime | `ONNXRuntime-LICENSE.txt` and `ONNXRuntime-ThirdPartyNotices.txt` |
| Microsoft DirectML (Windows only) | `DirectML-LICENSE.txt` and `DirectML-ThirdPartyNotices.txt` |

## External tools

The CLI runs `ffmpeg` and `ffprobe` from [FFmpeg](https://ffmpeg.org/legal.html).
It also uses [yt-dlp](https://github.com/yt-dlp/yt-dlp#licensing) for YouTube
links. Install these tools separately and check the terms of the distributions
you use.
