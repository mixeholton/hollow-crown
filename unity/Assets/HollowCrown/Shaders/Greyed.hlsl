// The world while the player's Claimant is dead (GreyedWorld): grey, darker and a little cold. Every shader of the game's
// own ends with it, so there is no picture drawn twice for it; the panel is drawn over it and keeps its colours.
#ifndef HOLLOW_CROWN_GREYED
#define HOLLOW_CROWN_GREYED

half _HollowGrey; // for all materials at once: 0 as it is, 1 all grey

half3 Greyed(half3 colour)
{
    half light = dot(colour, half3(0.2126, 0.7152, 0.0722));
    return lerp(colour, light * half3(0.66, 0.70, 0.78), _HollowGrey);
}
#endif
