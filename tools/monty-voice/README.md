# Monty's voice

Monty Shallot's lines in Know Your Onions are recordings, made with the free
[Kokoro](https://huggingface.co/hexgrad/Kokoro-82M) voice model (Apache 2.0): voice `bm_george`, slowed and
lowered a little. Barry chose the voice on 23 December 2026.

Each recording is `src/BoardGames.App/wwwroot/audio/monty/<name>.mp3`, named after a hash of its words
(`OnionScript.ClipOf`). **After changing or adding a line in `onions.txt` or `OnionScript.cs`, record it**, or
the test `EveryLineMontySays_IsRecorded` fails. Only lines without a recording are made.

```sh
python3 -m venv venv && venv/bin/pip install kokoro-onnx soundfile    # and ffmpeg on the path
curl -LO https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.0/kokoro-v1.0.onnx
curl -LO https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.0/voices-v1.0.bin
dotnet run --project tools/BoardGames.MontyLines -c Release > lines.tsv
venv/bin/python tools/monty-voice/record.py lines.tsv src/BoardGames.App/wwwroot/audio/monty \
    --model kokoro-v1.0.onnx --voices voices-v1.0.bin --tidy
```

Keep the model files out of the repository. `SPOKEN` in `record.py` respells words the model gets wrong.
