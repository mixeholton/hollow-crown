// The world while the player's Claimant is dead (GreyedWorld): grey, darker and a little cold. Every shader of the game's
// own ends with it, so there is no picture drawn twice for it; the panel is drawn over it and keeps its colours.
// And the night where the player's team does not see (DarkWorld): over the grounds and whatever stands on them, not over
// what is only told by a mark on the ground.
#ifndef HOLLOW_CROWN_GREYED
#define HOLLOW_CROWN_GREYED

half _HollowGrey; // for all materials at once: 0 as it is, 1 all grey

half3 Greyed(half3 colour)
{
    half light = dot(colour, half3(0.2126, 0.7152, 0.0722));
    return lerp(colour, light * half3(0.66, 0.70, 0.78), _HollowGrey);
}

TEXTURE2D(_HollowFog); // a pixel to a cell of the map: 1 seen, 0 not
SAMPLER(sampler_HollowFog);
float4 _HollowFogPlace; // xy one over the map's size in metres; z how dark it is, 0 for no night at all

half Seen(float2 at) { return SAMPLE_TEXTURE2D_LOD(_HollowFog, sampler_HollowFog, at * _HollowFogPlace.xy, 0).r; }

/// What shines by itself still does, a little dimmer: a candle in the dark.
half3 Fogged(half3 colour, float3 world, half glow)
{
    if (_HollowFogPlace.z <= 0) return colour;
    half seen = 0.36h * Seen(world.xz) + 0.16h * (Seen(world.xz + float2(0.8, 0.3)) + Seen(world.xz + float2(-0.3, 0.8)) + Seen(world.xz + float2(-0.8, -0.3)) + Seen(world.xz + float2(0.3, -0.8)));
    half dark = (1.0h - smoothstep(0.2h, 0.8h, seen)) * _HollowFogPlace.z;
    half light = dot(colour, half3(0.2126, 0.7152, 0.0722));
    half3 night = lerp(colour, light * half3(0.62, 0.74, 1.05), 0.65h) * 0.32h;
    return lerp(colour, lerp(night, colour * 0.75h, saturate(glow)), dark);
}
#endif
