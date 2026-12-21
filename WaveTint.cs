// SPDX-License-Identifier: MIT
using System;

enum WaveState { Normal, Exit, Armed, Alarm, Offline }

// The render threads smooth their own weights. No shared mutable frame data.
sealed class WaveTint {
    public float green,gold,silver,red;
    bool initialized;
    public void Step(WaveState state,double dt,double time){
        float k=initialized ? (float)(1-Math.Exp(-Math.Max(0,dt)*(state==WaveState.Alarm?22:5))) : 1;
        initialized=true;
        green+=((state==WaveState.Armed?1:0)-green)*k;
        gold+=((state==WaveState.Exit?1:0)-gold)*k;
        silver+=((state==WaveState.Offline?1:0)-silver)*k;
        red+=((state==WaveState.Alarm?1:0)-red)*k;
        Brightness=1+gold*(float)(.19*Math.Sin(2.55*time));
    }
    public float Brightness {get;private set;}
}
