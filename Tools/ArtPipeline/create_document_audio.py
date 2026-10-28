"""Three original synthesized guild-paperwork cues; never rewrites previous audio."""
from pathlib import Path
import json
import numpy as np
from scipy.io.wavfile import write
from create_guild_audio import RATE, noise

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/"Assets/Resources/Audio"
OUT.mkdir(parents=True,exist_ok=True)
report=[]

def emit(name,y,level):
    edge=min(110,len(y)//10)
    y[:edge]*=np.linspace(0,1,edge)
    y[-441:]*=np.linspace(1,0,441)
    y=y/max(float(np.max(np.abs(y))),1e-9)*level
    target=OUT/(name+".wav")
    write(target,RATE,(y*32767).astype(np.int16))
    report.append(dict(name=target.name,sample_rate=RATE,channels=1,seconds=round(len(y)/RATE,3),peak=round(float(np.max(np.abs(y))),3)))

t=np.arange(int(RATE*.28))/RATE
# A firm wooden/rubber thump with a brief papery contact, no metallic ring.
stamp=(np.sin(2*np.pi*128*t)*np.exp(-t*33)*.7
       +np.sin(2*np.pi*68*t)*np.exp(-t*24)*.35
       +noise(.28,180,4200)*np.exp(-t*75)*.8)
emit("sfx_stamp",stamp,.70)

t=np.arange(int(RATE*.30))/RATE
# Paper flexing over, followed by a small landing flap.
envelope=np.exp(-((t-.075)/.033)**2)+.50*np.exp(-((t-.18)/.019)**2)
flip=noise(.30,650,11000)*envelope
flip+=np.sin(2*np.pi*240*t)*np.exp(-((t-.185)/.018)**2)*.045
emit("sfx_card_flip",flip,.36)

t=np.arange(int(RATE*.16))/RATE
memo=noise(.16,1200,10500)*np.sin(np.pi*np.minimum(t/.16,1))**3
memo+=np.sin(2*np.pi*780*t)*np.exp(-t*80)*.018
emit("sfx_memo",memo,.22)

(ROOT/"Docs/Art/document_audio_report.json").write_text(json.dumps({"method":"Original procedural synthesis; no external samples","assets":report},indent=2),encoding="utf-8")
print(json.dumps(report,indent=2))

