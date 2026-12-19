// SPDX-License-Identifier: MIT
#version 330 compatibility
uniform sampler2D surface;
uniform vec4 tone;
in vec2 uv;
out vec4 color;
vec3 blur(float level){
    vec2 d=exp2(level)*.63/tone.xy;
    return .25*(textureLod(surface,uv+d,level).rgb+textureLod(surface,uv-d,level).rgb+
        textureLod(surface,uv+vec2(d.x,-d.y),level).rgb+textureLod(surface,uv+vec2(-d.x,d.y),level).rgb);
}
void main(){
    vec3 base=vec3(8.,10.,18.)/255.;
    vec3 core=textureLod(surface,uv,0.).rgb;
    float stepScale=clamp(log2(tone.x*.001),-.45,1.35);
    vec3 near=.36*blur(1.25+stepScale)+.44*blur(2.92+stepScale);
    vec3 haze=.66*blur(4.5+.6*stepScale)+.89*blur(6.);
    vec3 light=core*1.16+near+haze;
    vec3 ink=1.-exp(-light);
    vec2 p=uv-.5;
    float fade=(1.-smoothstep(.38,.5,abs(p.y)))*(1.-smoothstep(.435,.5,abs(p.x)));
    vec3 air=vec3(.007,.017,.05)*exp(-dot(p*p,vec2(12.,18.)));
    color=vec4(base+(ink+air)*fade,1.);
}
