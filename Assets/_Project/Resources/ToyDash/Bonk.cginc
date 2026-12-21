// Clear the center and stipple the edges consistently across overlapping animals.
float4 _BonkFocus;
half _BonkRider;

half3 BonkLight(float3 ray, float2 pixel, half facing)
{
    if (_BonkRider > .5)
        return half3(1.65,.77,.038) * (1 - smoothstep(.16,.55,abs(facing)));
    if (_BonkFocus.w > 0)
    {
        float3 target = _BonkFocus.xyz - _WorldSpaceCameraPos;
        float depth = dot(ray,target) / max(.001,dot(target,target));
        if (depth > 0 && depth < 1)
        {
            float3 offset = (ray/depth-target) / _BonkFocus.w;
            offset.y *= .54;
            float fade = (1-smoothstep(.55,.96,length(offset))) *
                         smoothstep(0,.16,(1-depth)*length(target)/_BonkFocus.w);
            float noise = frac(52.982*frac(dot(floor(pixel),float2(.06711,.005837))));
            clip(1 - fade - noise - .00001);
        }
    }
    return 0;
}
