// SPDX-License-Identifier: MIT
#version 330 compatibility
in vec3 radiance;
in float pin;
out vec4 color;
void main(){
    vec2 uv=gl_PointCoord*2.-1.;
    float r=dot(uv,uv);
    float s=max(0.,1.-r);
    color=vec4(radiance*s*s*(1.+pin*1.3),1.);
}
