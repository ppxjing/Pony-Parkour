float StarWave(float height, float horizontal)
{
    return frac(height * 1.12 + _Time.y * .78 + .15 * sin(horizontal * 6.28));
}

float3 StarGradient(float wave)
{
    float3 peach = float3(1, .37, .50);
    float3 lemon = float3(1, .88, .25);
    float3 mint = float3(.23, 1, .85);
    return wave < .3333 ? lerp(peach, lemon, smoothstep(0, .3333, wave)) :
        wave < .6667 ? lerp(lemon, mint, smoothstep(.3333, .6667, wave)) :
        lerp(mint, peach, smoothstep(.6667, 1, wave));
}
