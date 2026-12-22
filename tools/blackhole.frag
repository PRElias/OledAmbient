#version 300 es
precision highp float;
uniform vec2 resolution;
uniform float phase;
out vec4 color;
const float PI=3.14159265359;

float hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
float noise(vec2 p){
    vec2 i=floor(p),f=fract(p);f=f*f*(3.0-2.0*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+1.0),f.x),f.y);
}
mat2 rotate(float a){return mat2(cos(a),-sin(a),sin(a),cos(a));}
float turbulence(vec2 p){
    return .54*noise(p)+.27*noise(p*2.07+3.1)+.13*noise(p*4.17-2.7)+.06*noise(p*8.31);
}
vec3 plasma(float radius,float angle,float strength){
    vec2 uv=vec2(cos(angle),sin(angle))*radius;
    float clouds=turbulence(rotate(phase)*uv*9.0+vec2(radius*3.0,0));
    float detail=turbulence(rotate(-phase*2.0)*uv*27.0);
    float filaments=.5+.5*sin(radius*230.0+4.0*sin(angle*5.0+phase)+clouds*13.0);
    float fine=.5+.5*sin(radius*530.0+sin(angle*9.0-phase*2.0)*3.0+detail*9.0);
    float structure=.24+.55*clouds+.16*filaments+.12*fine;
    float heat=clamp((1.2-radius)*.7+structure*.45,0.,1.);
    vec3 amber=mix(vec3(.65,.16,.028),vec3(1.0,.64,.25),heat);
    amber=mix(amber,vec3(1.0,.91,.70),pow(heat,4.0)*.65);
    float doppler=.62+.45*cos(angle-.2);
    return amber*structure*strength*doppler;
}

void main(){
    vec2 p=(2.0*gl_FragCoord.xy-resolution)/resolution.y;
    p-=vec2(.035*sin(phase),.012*cos(phase));
    p.y+=.015;
    p*=1.0+.012*sin(phase);
    float r=length(p),theta=atan(p.y,p.x);
    vec3 light=vec3(0);

    // Sparse, gravitationally deflected stars. No external images or footage.
    vec2 sky=p*(1.0+.048/(r*r+.035));
    vec2 cells=sky*70.0,cell=floor(cells),f=fract(cells);
    vec2 point=vec2(hash(cell+7.1),hash(cell+31.7))*.8+.1;
    float star=exp(-dot(f-point,f-point)*7000.0)*step(.9975,hash(cell));
    light+=star*vec3(.66,.74,.83)*(.3+.15*sin(phase*2.0+hash(cell)*6.28));

    // Edge-on accretion disk: dense filaments orbit around a dark central shadow.
    vec2 disk=vec2(p.x,p.y/.145);
    float dr=length(disk),da=atan(disk.y,disk.x);
    float diskMask=smoothstep(.40,.47,dr)*(1.0-smoothstep(1.38,1.88,dr));
    float shadow=smoothstep(.308,.315,r);
    if(diskMask>.001){
        float front=1.0-smoothstep(-.045,.02,p.y);
        float visible=mix(shadow,1.0,front);
        float radial=pow(.60/max(dr,.42),1.55);
        light+=plasma(dr,da,2.05*radial)*diskMask*visible;
    }

    // The back of the disk is lensed into the characteristic golden upper arc.
    float upper=smoothstep(-.015,.09,p.y);
    float arch=smoothstep(.319,.348,r)*(1.0-smoothstep(.57,.78,r))*upper;
    if(arch>.001){
        float sourceRadius=.46+(r-.335)*3.65;
        float bands=exp(-pow((r-.395)/.16,2.0));
        light+=plasma(sourceRadius,theta,1.75)*arch*bands;
    }
    float lower=1.0-smoothstep(-.085,.015,p.y);
    float secondary=exp(-pow((r-.335)/.013,2.0))*lower;
    light+=plasma(.56,theta,1.1)*secondary;

    // Thin photon ring, halo and very faint horizontal scattering.
    float photon=exp(-pow((r-.317)/.0038,2.0));
    light+=vec3(1.,.70,.31)*photon*.6;
    float halo=exp(-pow((r-.39)/.16,2.0))*shadow;
    light+=vec3(.8,.30,.055)*halo*.065;
    float bloom=exp(-p.y*p.y*100.0)*exp(-p.x*p.x*.8);
    light+=vec3(.7,.25,.035)*bloom*.075;
    light*=.97+.03*sin(phase*2.0);

    // Filmic rolloff, restrained highlights and true black around the subject.
    light=vec3(1.0)-exp(-light*1.65);
    light*=1.0-smoothstep(1.5,3.0,length(p))*.35;
    color=vec4(pow(max(light,0.),vec3(.86)),1.0);
}
