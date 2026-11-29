"""Synthesises the stall's short sound cues into game/audio/*.wav (DESIGN.md → Nadirlik, Satıldı).

Every sound is made here from sine partials and filtered noise, so there is no third-party audio and no licence
to track. Cues are short (≤ 1.5 s) and peak at -6 dBFS; the game plays them a further 12 dB down so they never
cover the stream's voice.

    python art/gen_sounds.py
"""

import math
import random
import struct
import wave
from pathlib import Path

RATE = 44100
OUT = Path(__file__).resolve().parent.parent / "game" / "audio"
rng = random.Random(7)


def silence(seconds: float) -> list[float]:
    return [0.0] * int(RATE * seconds)


def mix(
    base: list[float], add: list[float], at: float = 0.0, gain: float = 1.0
) -> list[float]:
    start = int(RATE * at)
    if len(base) < start + len(add):
        base = base + [0.0] * (start + len(add) - len(base))
    for i, v in enumerate(add):
        base[start + i] += v * gain
    return base


def partials(
    freqs: list[tuple[float, float]], seconds: float, decay: float
) -> list[float]:
    """Sum of decaying sines; freqs is (frequency, amplitude)."""
    n = int(RATE * seconds)
    return [
        sum(a * math.sin(2 * math.pi * f * i / RATE) for f, a in freqs)
        * math.exp(-i / RATE * decay)
        for i in range(n)
    ]


def noise(
    seconds: float, cutoff: float, attack: float, decay: float, rise: float = 0.0
) -> list[float]:
    """Low-passed white noise with an attack/decay envelope (paper, velvet, wax)."""
    n = int(RATE * seconds)
    alpha = 1 - math.exp(-2 * math.pi * cutoff / RATE)
    y, out = 0.0, []
    for i in range(n):
        y += alpha * (rng.uniform(-1, 1) - y)
        t = i / RATE
        env = (
            min(1.0, t / attack) * math.exp(-max(0.0, t - attack) * decay)
            if attack > 0
            else math.exp(-t * decay)
        )
        if rise:
            env *= min(1.0, t / rise)
        out.append(y * env)
    return out


def knock(freq: float, seconds: float = 0.25, decay: float = 28) -> list[float]:
    """A wooden knock: a low body tone with a pitch drop, plus a click of noise."""
    n = int(RATE * seconds)
    body = []
    phase = 0.0
    for i in range(n):
        t = i / RATE
        phase += 2 * math.pi * freq * (1 + 0.6 * math.exp(-t * 60)) / RATE
        body.append(
            (math.sin(phase) + 0.35 * math.sin(2.7 * phase)) * math.exp(-t * decay)
        )
    return mix(body, noise(0.03, 3500, 0.0, 160), gain=0.6)


def bell(base: float, seconds: float, decay: float) -> list[float]:
    # Inharmonic partials of a small hand bell.
    return partials(
        [(base, 1.0), (base * 2.76, 0.45), (base * 5.4, 0.22), (base * 8.9, 0.08)],
        seconds,
        decay,
    )


def write(name: str, samples: list[float]) -> None:
    peak = max(abs(s) for s in samples) or 1.0
    scale = 0.5 / peak  # -6 dBFS
    fade = int(RATE * 0.01)
    for i in range(fade):  # no click at the end
        samples[-1 - i] *= i / fade
    OUT.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUT / f"{name}.wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(
            b"".join(
                struct.pack("<h", int(max(-1, min(1, s * scale)) * 32767))
                for s in samples
            )
        )
    print(OUT / f"{name}.wav")


# Sıradan: an object put down on the walnut.
write("siradan", knock(150, 0.3, 22))
# Nadir: the linen card slides in (the seal has its own cue).
write("nadir", noise(0.4, 1800, 0.08, 9))
write("muhur", mix(knock(85, 0.35, 16), noise(0.12, 900, 0.0, 30), gain=0.5))
# Destansı: velvet tray slides up, then a soft brass tink as it stops.
write("destansi", mix(noise(0.7, 600, 0.25, 6), bell(1850, 0.6, 9), at=0.6, gain=0.35))
# Efsanevi: the case's lock clicks twice, then a small hand bell.
efs = mix(silence(1.5), knock(900, 0.06, 90), at=0.0, gain=0.6)
efs = mix(efs, knock(1100, 0.06, 90), at=0.09, gain=0.5)
efs = mix(efs, bell(1320, 1.2, 3.2), at=0.3, gain=0.8)
write("efsanevi", efs)
# A bid: a pencil scratch on the tag.
write("teklif", noise(0.18, 5200, 0.02, 18))
# Sold: the gavel, then the seal pressed.
sold = mix(silence(0.7), knock(190, 0.3, 20))
sold = mix(sold, knock(80, 0.35, 14), at=0.18, gain=0.8)
write("satildi", sold)
