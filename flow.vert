// SPDX-License-Identifier: MIT
#version 330 compatibility
uniform vec4 scene;    // framebuffer, time, core heat
uniform vec4 tint;     // armed, exit, disconnected, alert
uniform vec4 dynamics; // age, impulse, ripple amplitude, travelling wave strength
out vec3 radiance;
out float pin;
const float TAU=6.283185307;
uint hash(uint v) {
    v ^= v>>16; v*=0x7feb352du; v^=v>>15; v*=0x846ca68bu; return v^(v>>16);
}
float rand(uint i) {return float(hash(i))*(1.0/4294967296.0);}
float sq(float x) {return x*x;}
float peak(float v) {return sq(sq(.5+.5*v));}

// One phase field for both sides of each crest. Harmonics are periodic in
// azimuth so that the surface is continuous even at the polar seam.
float ridge(float a,float t) {
    return .57*sin(3.*a+1.23*t+.6*cos(2.*a-t))
         + .31*cos(5.*a-1.74*t)+.18*sin(8.*a+t*2.35)
         + .083*cos(13.*a-t*3.1)+.038*sin(21.*a+3.6*t);
}
void main() {
    uint id=uint(gl_VertexID);
    vec4 r=vec4(rand(id+721u),rand(id+300001u),rand(id+600013u),rand(id+932005u));
    vec4 n=vec4(rand(id+1252003u),rand(id+1530123u),rand(id+1837137u),rand(id+2137137u))-.5;
    float t=scene.z, heat=scene.w, age=dynamics.x, kick=dynamics.y;
    float pulse=dynamics.z;
    float wide=smoothstep(.285,.55,scene.y/scene.x);
    float scale=min(scene.x/1000.,scene.y/283.);
    float size=1., energy=1.;
    vec3 pos=vec3(0.), pigment=vec3(1.);
    float glitter=peak(sin(t*(2.+r.w*2.)+TAU*r.z));
    pin=0.;
    if(id<108000u){
        // A tight white-water rim inside a slower, translucent blue swell.
        bool inner=id<56000u;
        // Pack a fraction of the particles into thin streams running along
        // the crests. The rest make up the diffuse skirt and the spray.
        bool silk=n.w<-.30;
        float u=r.y*2.-1.;
        if(silk)u=(floor(u*6.)+.5)/6.+.015*n.x;
        float s=abs(u), outflow=sign(u)*s*s;
        float a=r.x*TAU+t*(inner?.41:-.22)+.081*sin(1.7*t+r.z*TAU)+.25*outflow;
        float side=cos(a), front=sin(a);
        float localTime=inner?t:t+.86;
        float curl=ridge(a,localTime);
        float rib=ridge(a+.23*outflow,localTime-.52*outflow);
        float edge=sq(sq(side));
        float tuft=peak(cos(6.*a-t*2.+rib*1.6));
        float foam=silk?0.:pow(r.z,5.);
        float trail=sq(1.-s);
        float surge=kick*(edge*18.+15.*tuft+5.);
        float rad=(inner?106.:177.)+8.*sin(t*1.66)+12.*curl+4.*cos(2.*a+t)
                 +(inner?-9.:14.)*kick+12.*pulse;
        float crest=inner ? 6.+17.*rib+edge*5.+tuft*6. :
                            -3.+24.*rib+edge*16.+tuft*12.;
        float flow=TAU*(2.*u+t*.41)+a*4.+rib;
        float radius=rad+outflow*(inner?33.:58.)+4.*sin(flow)+n.x*((silk?.8:4.)+foam*24.);
        float y=mix(-28.+12.*rib,crest+surge,1.-s*s)+3.5*cos(flow)
               +n.y*((silk?.9:6.)+foam*(24.+kick*32.))+foam*tuft*10.;
        pos=vec3(side*radius,y,front*radius);
        float bright=.5+.5*sin(a*3.+t*1.65+curl);
        vec3 ice=mix(vec3(.062,.11,1.),vec3(.023,.81,1.),bright);
        vec3 cold=inner?mix(ice,vec3(.72,.96,1.),.10+.82*trail):ice;
        vec3 hot=mix(vec3(1.,.059,.004),vec3(1.,.43,.018),.28+.7*bright);
        hot=mix(hot,vec3(1.,.72,.38),trail*(.13+.54*smoothstep(.46,1.35,age)));
        pigment=mix(cold,hot,inner?heat:heat*.12);
        float light=(.51+.32*bright+.32*tuft+.25*glitter)*(.32+.68*r.w);
        energy=light*(.20+.80*trail)*(1.-.55*foam);
        if(inner)energy*=.60-.14*kick;
        else energy*= (.13+.19*edge+.22*tuft)*(1.-.90*heat);
        size=1.80+1.12*r.w+.33*glitter;
        if(silk){
            size=2.1;
            energy*=1.24+.92*sin(3.*a-3.1*t+u*5.);
        }
    }else if(id<178000u){
        // Sparse rolling surface, with individual specks visible in the foreground.
        float a=TAU*r.x+.064*t;
        float rad=138.+r.y*510.+12.*sin(t+7.*a);
        float x=rad*cos(a),z=rad*sin(a)*.78;
        // The current passes behind the ring on the left and in front on the right.
        float stream=sin(.009*x-.7*t)*.46+.33*sin(.016*x+.9*t)+.0023*x;
        float bank=exp(-sq((z-140.*stream)*.009));
        float bend=.015*x-.011*z+1.24*t;
        float h=sin(bend+.8*sin(.021*z-t))*.63+.37*cos(z*.025+1.35*t+x*.007);
        float seam=peak(h);
        float lift=26.*h+11.*cos(.023*x+.009*z-t*1.4)+14.*sin(.007*x-.013*z+.8*t);
        pos=vec3(x,-25.+lift+n.y*(6.+24.*seam)+32.*kick*seam,z);
        float f=smoothstep(120.,212.,rad)*(1.-smoothstep(335.,635.,rad));
        float luminance=.35+.65*glitter;
        pigment=mix(vec3(.076,.15,.87),vec3(.38,.84,1.),.48+.48*h);
        pigment=mix(pigment,vec3(1.,.32,.08),heat*.72);
        size=1.32+1.68*r.w+.58*seam;
        energy=f*(.054+.23*seam+.048*h*h+.32*bank)*(.13+.87*r.w)*luminance;
        // Sparse highlights follow the moving ridges which pushed them up.
        // The birth and landing fade out, so wrapping a trajectory is invisible.
        if(r.w<.032){
            float flight=fract(n.z+.5+t*(.24+.17*r.z));
            float arc=4.*flight*(1.-flight);
            float orbit=150.+100.*r.y+flight*(120.+130.*r.z);
            float aa=a+.43*flight;
            pos=vec3(cos(aa)*orbit,-40.+arc*(22.+67.*r.z+kick*55.)+lift*.48,sin(aa)*orbit*.73);
            energy=.43*arc*arc*(.10+glitter)*(.21+.79*r.y);
            size=1.6+1.15*r.y+1.35*glitter;
            pigment=mix(vec3(.30,.72,1.),vec3(1.,.51,.145),heat);
            pin=1.;
        }
        if(r.w>.982){
            pos.z*=.66;
            pos.y+=(40.+105.*r.z)*(.55+.45*sin(t*.71+TAU*r.x));
            size+=1.1*glitter;energy=f*(.018+.25*glitter);pin=1.;
        }
    }else{
        // A detaching, breaking wave. Particles share a launch time and
        // travel outwards even after the centre has returned to ice blue.
        float power=dynamics.w;
        float q=age/1.92;
        float path=q*(1.16-.16*q);
        float a=TAU*r.x+.16*t+.051*sin(TAU*r.z+age*2.);
        float side=cos(a), front=sin(a),edge=sq(sq(side));
        bool silk=n.w<-.33;
        float spray=silk?0.:pow(r.z,5.);
        float rift=ridge(a,t*.83);
        float petals=peak(cos(a*7.+t*1.67+rift*1.8));
        float u=r.y*2.-1.;
        if(silk)u=(floor(u*8.)+.5)/8.+.012*n.y;
        float skirt=u*abs(u);
        float delay=age-.16*skirt;
        float rising=smoothstep(0.,.38,age)*(1.-smoothstep(.38,1.65,age));
        float height=(3.+rift*17.)+(12.+32.*edge+30.*petals+13.*rift-5.*front)*rising*power;
        float rad=101.+path*(347.+54.*power)+rift*(12.+27.*path)+6.*cos(2.*a+t*1.4);
        float sheet=sin(10.*a-9.*delay+3.*skirt+rift);
        float width=18.+42.*smoothstep(0.,.67,age);
        float lace=TAU*(2.5*u+t*.36)+rift*4.+a*5.;
        float drag=smoothstep(.27,1.72,age);
        rad+=width*skirt+sheet*4.+n.x*((silk?1.:5.)+29.*spray+drag*46.)+6.*sin(lace);
        float y=mix(height,-35.+12.*sheet,abs(skirt)) + 5.*sheet+4.*cos(lace)
               +n.y*((silk?1.:7.)+spray*43.+drag*19.)+spray*(.5+n.w)*rising*48.;
        pos=vec3(side*rad,y,front*rad*(1.-path*.4));
        float fire=clamp(.17+.85*q+.29*abs(u)+.12*rift-.16*petals,0.,1.);
        pigment=mix(vec3(1.,.49,.045),vec3(1.,.14,.005),smoothstep(.04,.65,fire));
        pigment=mix(pigment,vec3(1.,.035,.021),smoothstep(.56,1.,fire));
        float envelope=smoothstep(.0,.125,age)*(1.-smoothstep(.65,1.92,age));
        energy=power*envelope*(.21+.53*r.w)*(.37+.42*edge+.42*petals+.23*glitter)
               *(.28+.72*sq(1.-abs(u)))*(1.-.52*spray)*(.44+.58*smoothstep(.06,.68,age));
        size=1.85+1.27*r.w+.52*glitter;
        if(silk)energy*=1.+.67*sin(a*4.+lace*2.);
        pin=.48*spray;
    }
    float tilt=mix(.245,.309,wide)+.013*sin(t*.57);
    float depth=pos.z*sqrt(1.-tilt*tilt)+pos.y*tilt;
    float p=1480./(1480.-depth);
    vec2 xy=vec2(pos.x,(pos.y-pos.z*tilt)*mix(.92,1.09,wide))*p;
    xy.y+=4.+2.*sin(t*.72);
    vec2 norm=xy*scale/scene.xy;
    float fade=(1.-smoothstep(.37,.5,abs(norm.y)))*(1.-smoothstep(.39,.515,abs(norm.x)));
    float diameter=size*p*scale;
    // Keep power constant as a small point crosses pixel boundaries.
    gl_PointSize=max(2.35,diameter);
    // Retain the warm fronts from individual readings over the green field.
    float level=max(max(pigment.r,pigment.g),pigment.b);
    float cold=1.-smoothstep(.0,.42,pigment.r-pigment.b);
    float glint=clamp(pigment.r*.93,0.,1.);
    vec3 emerald=vec3(.004+.57*glint,1.,.16+.33*pigment.g+.46*glint);
    vec3 amber=vec3(1.,.40+.36*pigment.g,.012+.18*glint);
    vec3 crimson=vec3(1.,.009+.045*glint,.012+.036*glint);
    float green=tint.x*cold;
    pigment=pigment*max(0.,1.-green-tint.y-tint.z-tint.w)+level*(
        green*emerald+tint.y*amber*(1.+.19*sin(2.55*t))+
        tint.z*vec3(.23,.252,.28)+tint.w*crimson);
    radiance=pigment*energy*fade*(.75+.39*smoothstep(-190.,130.,depth))*sq(diameter/gl_PointSize);
    gl_Position=vec4(norm*2.,0.,1.);
}
