"""Records Monty Shallot's lines for Know Your Onions with the free Kokoro voice model. See README.md.

Reads "name<TAB>words" lines (from BoardGames.MontyLines), and writes name.mp3 for each one that has no
recording yet. With --tidy it also deletes recordings no line uses any more.
"""
import argparse
import os
import pathlib
import re
import subprocess
from concurrent.futures import ProcessPoolExecutor

RATE = 24000
engine = None

# Words the model says wrongly, and how to spell them for it.
SPOKEN = {
    "Qwerty": "Kwerty", "Keswick": "Kezzick", "Wycombe": "Wickum", "Mwaaargh": "Waargh", "Gryffindor": "Griffin-door",
    "Llanwrtyd": "Lan-oortid", "aspidistra": "aspi-distra", "Ascot": "Askut", "Boatswain": "Bosun",
}


ONES = """ one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen
seventeen eighteen nineteen""".replace("\n", " ").split(" ")
TENS = "  twenty thirty forty fifty sixty seventy eighty ninety".split(" ")


def two_digits(n):
    return ONES[n] if n < 20 else (TENS[n // 10] + ("-" + ONES[n % 10] if n % 10 else ""))


def years(words):
    """The model reads 1932 as nineteen hundred and thirty-two: years from 1100 to 1999 are spelt out."""
    def year(m):
        first, last = int(m[1]), int(m[2])
        if m[3] and last >= 20 and last % 10 == 0:
            return f"{two_digits(first)} {TENS[last // 10][:-1]}ies"  # the 1630s
        return two_digits(first) + (" hundred" if last == 0 else f" oh {ONES[last]}" if last < 10 else " " + two_digits(last))
    return re.sub(r"(?<![\d,])(1[1-9])(\d\d)(s?)(?!,?\d)", year, words)


def spoken(words):
    for word, sound in SPOKEN.items():
        words = re.sub(rf"\b{re.escape(word)}\b", sound, words)
    return years(words)


def start(model, voices):
    global engine
    import onnxruntime
    from kokoro_onnx import Kokoro
    options = onnxruntime.SessionOptions()
    options.intra_op_num_threads = 1
    session = onnxruntime.InferenceSession(model, options, providers=["CPUExecutionProvider"])
    engine = Kokoro.from_session(session, voices)


def record(job):
    name, words, out, voice, speed, pitch = job
    samples, rate = engine.create(spoken(words), voice=voice, speed=speed, lang="en-gb")
    target = pathlib.Path(out) / f"{name}.mp3"
    part = target.with_suffix(".part")
    # Playing the samples slower lowers the voice; loudnorm brings every line to the same level.
    filters = f"asetrate={round(rate * pitch)},aresample={RATE},loudnorm=I=-18:TP=-2,aresample={RATE}"
    subprocess.run(
        ["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(rate), "-ac", "1", "-i", "-", "-af", filters,
         "-ac", "1", "-b:a", "32k", "-map_metadata", "-1", "-f", "mp3", str(part)],
        input=samples.astype("<f4").tobytes(), check=True)
    part.replace(target)
    return name


def main():
    args = argparse.ArgumentParser()
    args.add_argument("lines")
    args.add_argument("out")
    args.add_argument("--model", required=True)
    args.add_argument("--voices", required=True)
    args.add_argument("--voice", default="bm_george")
    args.add_argument("--speed", type=float, default=0.95)
    args.add_argument("--pitch", type=float, default=0.93)
    args.add_argument("--tidy", action="store_true")
    a = args.parse_args()

    out = pathlib.Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    lines = dict(l.rstrip("\n").split("\t", 1) for l in open(a.lines, encoding="utf-8") if "\t" in l)
    jobs = [(n, w, a.out, a.voice, a.speed, a.pitch) for n, w in lines.items() if not (out / f"{n}.mp3").exists()]
    print(f"{len(lines)} lines, {len(jobs)} to record")
    with ProcessPoolExecutor(os.cpu_count(), initializer=start, initargs=(a.model, a.voices)) as pool:
        for i, _ in enumerate(pool.map(record, jobs), 1):
            if i % 100 == 0:
                print(i, flush=True)
    if a.tidy:
        for f in out.glob("*.mp3"):
            if f.stem not in lines:
                f.unlink()


if __name__ == "__main__":
    main()
