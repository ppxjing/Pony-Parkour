"""Rebuild the stereo Sahur cue with NumPy from the supplied 24 kHz rock fill."""
import argparse
import wave
from pathlib import Path

import numpy as np

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("pcm", type=Path, help="Path to Sahur-rock-fill.pcm")
parser.add_argument("--output", type=Path, default=Path(__file__).resolve().parents[1] /
                    "Assets/_Project/Resources/ToyDash/Sahur/Drum.wav")
args = parser.parse_args()

# SourcePublish Sahur-rock-fill.pcm is stereo signed 16-bit at 24 kHz.
rate = 24000
source = np.fromfile(args.pcm, '<i2').reshape(-1, 2) / 32768
if source.shape != (120013, 2):
    parser.error("Expected the original 120013-frame stereo rock fill")
track = np.zeros((int(rate * 6.2), 2))
lead = round(.32 * rate)
hit = round(4.98 * rate)
track[lead:lead+len(source)] = source * 2.85
rng = np.random.default_rng(212)


def noise(n, coefficient):
    samples = rng.uniform(-1, 1, n)
    value = 0.
    for i, sample in enumerate(samples):
        value += coefficient * (sample - value)
        samples[i] = value
    return samples


def body(t, hz, sweep):
    phase = 2*np.pi*hz*(t + .5*sweep*t*t)
    return np.sin(phase) + .24*np.sin(phase*2.01) + .1*np.sin(phase*3.03)


# Rising Sahur charge and pitched courier impact follow RecoveryGiftSound.
t = np.arange(round(.97*rate))/rate
u = t/.97
charge = (.17*body(t, 164, 2.3/.97) + .61*noise(len(t), .22)) * u**.7
charge *= (.85+.15*np.sin(30*t)) * np.clip((.97-t)/.12, 0, 1)
start = hit-round(1.04*rate)
track[start:start+len(t)] += .55*charge[:, None]
# Leave a short pocket after the penultimate beat for the final blow.
track[hit-1440:hit] *= np.linspace(1, .28, 1440)[:, None]
t = np.arange(len(track)-hit)/rate
wood = body(t, 115, -.57/.46) * np.exp(-2.7*t/.46)
wood *= np.clip((.46-t)/.12, 0, 1)
# Low drum body, a woody crack audible on small speakers and a decaying rumble.
phase = 2*np.pi*(56*t + 2.7*(1-np.exp(-36*t)))
thud = np.exp(-4.5*t) * (.78*np.sin(phase) + .26*np.sin(phase*3))
crack = np.exp(-33*t)*(.52*np.sin(2*np.pi*540*t) + .75*noise(len(t),.6))
tail = 1.2*noise(len(t),.035)*np.exp(-3.8*t)
slam = (.58*wood + thud + crack + tail) * np.minimum(1, t/.002) * np.minimum(1,(t[-1]-t)/.16)
track[hit:] += slam[:, None]
# Preserve dynamics below the knee, with stereo-linked peak limiting.
peak = np.max(abs(track), axis=1)
loud = peak > .55
track[loud] *= ((.55+.39*np.tanh((peak[loud]-.55)/.39))/peak[loud])[:, None]
with wave.open(str(args.output), 'wb') as output:
    output.setparams((2, 2, rate, 0, 'NONE', ''))
    output.writeframes(np.rint(track*32767).astype('<i2').tobytes())
