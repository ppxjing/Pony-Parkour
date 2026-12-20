float4 _Shepherd, _Flock;
half _CutawayFade;

void ClipSightline(float3 worldPos, float4 screenPos, half prop)
{
    float3 offset = worldPos - _WorldSpaceCameraPos;
    float3 toPlayer = _Shepherd.xyz - _WorldSpaceCameraPos;
    float height = max(.01, _Shepherd.w);
    float depth = dot(offset, toPlayer) / max(.001, dot(toPlayer, toPlayer));
    // Wool may hide the shepherdess. Only fade wool immediately around the lens.
    float visible = smoothstep(.18, .55, length(offset) / height);
    if (prop > .5 && depth > 0 && depth < 1)
    {
        // Project onto the player's plane so the opening stays the same size through all layers.
        float3 delta = (offset / depth - toPlayer) / height;
        delta.y *= .85;
        float front = smoothstep(0, .12 * height, (1 - depth) * length(toPlayer));
        visible *= lerp(1, smoothstep(.74, 1.25, length(delta)), front);
    }
    if (prop > .5 && _Flock.w > 0)
    {
        float3 ball = _Flock.xyz - _WorldSpaceCameraPos;
        float3 ray = normalize(offset);
        float along = dot(ball, ray);
        if (along > length(offset))
            visible *= lerp(1, smoothstep(.98, 1.28, length(ball - along * ray) / _Flock.w),
                smoothstep(0, .12 * _Flock.w, along - length(offset)));
    }
    if (prop > .5) visible = lerp(1, visible, _CutawayFade);
    // Match the train's screen-space pattern across overlapping pieces of wool.
    float2 pixel = floor(screenPos.xy * _ScreenParams.xy / screenPos.w);
    float noise = frac(52.982 * frac(dot(pixel, float2(.06711, .005837))));
    clip(visible - noise - .00001);
}
