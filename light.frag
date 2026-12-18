#version 330 compatibility
uniform sampler2D surface;
uniform vec4 tone;
in vec2 uv;
out vec4 color;
vec3 blur(float level){
    vec2 stepUV=exp2(level)*.64/tone.xy;
    return .25*(textureLod(surface,uv+stepUV,level).rgb+textureLod(surface,uv-stepUV,level).rgb+
        textureLod(surface,uv+vec2(stepUV.x,-stepUV.y),level).rgb+textureLod(surface,uv+vec2(-stepUV.x,stepUV.y),level).rgb);
}
void main(){
    vec3 base=vec3(8.,10.,18.)/255.;
    vec3 core=textureLod(surface,uv,0.).rgb;
    vec3 glow=.54*blur(1.7)+.83*blur(3.4)+1.24*blur(4.9)+1.15*blur(6.);
    vec3 light=core*1.28+glow;
    float lum=max(light.r,max(light.g,light.b));
    vec3 ink=1.-exp(-light*1.28);
    ink+=.27*smoothstep(1.6,5.5,lum);
    vec2 p=uv-.5;
    float fade=1.-smoothstep(.36,.499,abs(p.y));
    vec3 aura=mix(vec3(.017,.042,.115),vec3(.105,.025,.007),tone.w)*exp(-dot(p*p,vec2(15.,21.)));
    color=vec4(base+(ink+aura)*fade,1.);
}
