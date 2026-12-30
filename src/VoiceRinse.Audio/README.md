# VoiceRinse.Audio

Restore speech in a .NET 10 application using Sidon or VoiceFixer.
The library works directly with mono PCM streams and uses ONNX Runtime.
You can use it without the VoiceRinse CLI, FFmpeg or Python.

## Restore a recording

Reference the `VoiceRinse.Audio` package in your project. This example reads
16 kHz audio and writes a restored 48 kHz recording using Sidon.

```csharp
using System.IO;
using VoiceRinse.Audio;

var options = new RestorationOptions(model: "sidon");
using var session = new RestorationSession(options);
using var input = File.OpenRead("input.pcm");
using var output = File.Create("output.pcm");
await session.RestoreAsync(input, output);
```

Both streams use raw mono PCM with 32-bit little-endian floating-point samples
(`f32le`) and no file header. Use `options.InputRate` and `options.OutputRate`
to configure your audio converter.

| Model | Input | Output |
| --- | --- | --- |
| `sidon` (default) | 16,000 Hz | 48,000 Hz |
| `voicefixer` | 44,100 Hz | 44,100 Hz |

Both streams must support seeking. The session reads from the start of the
input. Supply a separate, empty output stream at position zero that supports
writing and truncation. The session leaves both streams open. Discard partial
output if the operation fails or you cancel it.

## Choose a device

Target `net10.0` to run on the CPU. To use Sidon with DirectML on Windows x64,
target `net10.0-windows` and publish with `-r win-x64` to include `DirectML.dll`.

On the Windows target, Sidon tries the GPU by default. If DirectML fails,
the session restarts the recording on the CPU and keeps using the CPU for
subsequent recordings. Pass `device: Device.Cpu` or `device: Device.DirectMl`
to `RestorationOptions` to require a specific device. VoiceFixer uses the CPU.

## Reuse a session

Process recordings one at a time. Await each call before starting the next
one or disposing of the session. Pass `progress` to `RestoreAsync` to receive
a percentage after each block and `cancellationToken` to support cancellation.
Inference runs synchronously, so run restoration off the UI thread.

## Models and licenses

`RestorationOptions.AvailableModels` lists the available model IDs. On first
use, the session downloads any missing files for the selected model. To reuse
local weights, pass their directory as `modelDirectory` to `RestorationOptions`.
The library verifies the SHA-256 checksums of both cached and downloaded files.

The library uses the Apache License 2.0. Model weights have separate licenses.
See `THIRD-PARTY-NOTICES.md` in the package.
