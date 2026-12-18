#version 330 compatibility
uniform vec4 scene;
uniform vec4 dynamics;
out vec3 radiance;
out float pin;
const float TAU=6.283185307;
uint hash(uint v){
    v ^= v>>16; v*=0x7feb352du; v^=v>>15; v*=0x846ca68bu; return v^(v>>16);
}
float rand(uint i){return float(hash(i))*(1.0/4294967296.0);}
void main(){
    uint id=uint(gl_VertexID);
    vec4 r=vec4(rand(id+721u),rand(id+300001u),rand(id+500013u),rand(id+732005u));
    vec3 n=vec3(rand(id+952003u),rand(id+1300123u),rand(id+1437137u))-.5;
    float t=scene.z, heat=scene.w, age=dynamics.x, kick=dynamics.y;
    float sig=max(0.,dynamics.z);
    float pulse=sin(min(3.14159,sig*5.0))*exp(-sig*2.);
    float scale=min(scene.x/1000.,scene.y/319.);
    float size=1., energy=1.;
    vec3 pos=vec3(0.);
    vec3 cold=vec3(.025,.43,1.),hot=vec3(1.,.15,.013);
    pin=0.;
    if(id<90000u){
        // Bundles of luminous filaments orbit a deformed torus.
        float line=floor(r.x*33.);
        float strand=line/32.;
        float a=r.y*TAU+t*(.34+.16*strand);
        float flow=a*3.-t*1.1;
        float fold=sin(flow+.65*sin(2.*a+t*.8));
        float curl=sin(a*5.+t*1.65+strand*2.);
        float drift=cos(a*2.-t*.6);
        float phi=strand*TAU+2.*a-t*.87+.55*sin(flow);
        float scatter=pow(r.z,4.);
        float tube=5.+strand*12.+6.*fold+scatter*30.;
        float edge=pow(abs(cos(a)),8.);
        float R=122.+13.*fold+6.*curl+8.*sin(t*1.55)+tube*cos(phi)
                +kick*(48.+15.*curl)+pulse*14.+n.x*(2.+36.*scatter);
        float lift=19.*fold+6.*curl+9.*drift+tube*sin(phi)+n.y*(2.+36.*scatter);
        lift+=kick*(edge*42.+19.*sin(flow+strand)+10.*curl);
        pos=vec3(cos(a)*R,lift,sin(a)*R);
        float glint=pow(.5+.5*cos(a*4.-t*2.2+strand),5.);
        float hue=.5+.5*sin(2.*a-t*.78+fold*.47);
        cold=mix(vec3(.18,.018,.82),vec3(.014,.72,1.),smoothstep(.06,.79,hue));
        cold=mix(cold,vec3(.38,1.,1.),glint*.8);
        hot=mix(vec3(1.,.022,.034),vec3(1.,.57,.033),smoothstep(.22,.95,1.-hue));
        size=1.25+1.15*r.w;
        energy=(.155+.46*glint)*(.45+.55*r.w)*(1.-scatter*.7);
        if(line<3.) {energy*=2.2;size+=.45;}
    }else if(id<132000u){
        // Silk-like waves with parallax across the full width.
        float x=(r.x-.5)*1160.;
        float l=floor(r.y*76.)/75.-.5;
        float w=sin(x*.013-t*1.15+l*4.)*19.+cos(x*.021+t+.8*l)*13.;
        float a=x*.008+t*.54;
        pos=vec3(x, w+34.*sin(a+2.2*l)-22.+l*32.+n.y*6.,130.*l-62.);
        pos.y+=kick*25.*sin(x*.019-t*1.7+l);
        float edge=1.-smoothstep(330.,555.,abs(x));
        energy=(.045+.25*pow(r.w,3.))*edge*(.36+.64*smoothstep(100.,250.,abs(x)));
        size=1.+r.z*1.5;
        cold=mix(vec3(.13,.045,.72),vec3(.02,.65,1.),.5+.5*cos(a+3.*l));
        hot=mix(vec3(1.,.02,.05),vec3(1.,.43,.03),r.y);
    }else if(id<149000u){
        // A traveling shell of sparks that opens out from the signal.
        float a=r.x*TAU+.23*t;
        float q=clamp(age/1.75,0.,1.);
        float shell=1.-pow(1.-q,2.);
        float rad=117.+shell*(285.+n.x*110.)+14.*sin(a*4.+t);
        float height=sin(3.*a+t*.7)*21.+sin(8.*a-t)*8.+n.z*(12.+q*55.);
        pos=vec3(cos(a)*rad,height+kick*35.*abs(cos(a)),sin(a)*rad*.75);
        size=1.1+r.z*2.;
        energy=.85*smoothstep(0.,.13,q)*(1.-smoothstep(.18,1.,q))*dynamics.w;
        hot=vec3(1.,.16+.36*r.w,.018);
    }else{
        float a=TAU*r.x+.08*t*(1.+r.z);
        float radius=136.+pow(r.y,1.6)*405.;
        float lift=sin(t*.68+6.28*r.z)*21.+n.x*140.+kick*(60.*r.z);
        pos=vec3(cos(a)*radius,lift,sin(a)*radius*.72);
        float twinkle=pow(.5+.5*sin(t*(1.+r.w)+TAU*r.z),5.);
        size=1.+3.7*pow(r.w,8.)+twinkle;
        energy=(.014+.65*twinkle*pow(r.w,4.))*(1.-smoothstep(205.,525.,radius));
        pin=1.;
        cold=mix(vec3(.2,.38,1.),vec3(.44,1.,1.),r.y);
        hot=vec3(1.,.36,.055);
    }
    float tilt=.305+.043*sin(t*.62);
    float depth=pos.z*sqrt(1.-tilt*tilt)+pos.y*tilt;
    float p=1130./(1130.-depth);
    vec2 xy=vec2(pos.x,pos.y-pos.z*tilt)*p;
    xy.y+=4.*sin(t*.74);
    float fade=1.-smoothstep(.32,.493,abs(xy.y)*scale/scene.y);
    radiance=mix(cold,hot,smoothstep(0.,1.,heat))*energy*fade*(.78+.34*smoothstep(-140.,150.,depth));
    gl_Position=vec4(xy*2.*scale/scene.xy,0.,1.);
    gl_PointSize=max(1.2,size*p*scale);
}
