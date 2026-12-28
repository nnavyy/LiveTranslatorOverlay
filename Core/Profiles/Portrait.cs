using System;
using System.Linq;

namespace LiveTranslatorOverlay.Core.Profiles;

// Immutable so a preview, an undo entry and the saved profile can safely share a look.
public sealed record Portrait(string Head = "fox", string Mood = "bright", string Hat = "phones",
    string Glasses = "none", string Outfit = "hood", string Fur = "#FFA653", string Dye = "#55D6C2", string HatColor = "#55D6C2")
{
    public static readonly AvatarOption[] Heads = [new("fox", "Fox"), new("tabby", "Cat"), new("cub", "Bear"), new("bun", "Rabbit")];
    public static readonly AvatarOption[] Moods = [new("bright", "Curious"), new("wink", "Wink"), new("laugh", "Laugh"), new("chill", "Chill"),
        new("star", "Starry"), new("grump", "Grumpy"), new("dream", "Dreamy"), new("wow", "Surprised")];
    public static readonly AvatarOption[] Hats = [new("none", "None"), new("phones", "Headphones"), new("knit", "Beanie"), new("sprout", "Sprout"),
        new("cap", "Ball cap"), new("flower", "Daisy"), new("bow", "Bow"), new("frog", "Frog")];
    public static readonly AvatarOption[] Eyewear = [new("none", "None"), new("round", "Round"), new("square", "Square"), new("sun", "Sunglasses")];
    public static readonly AvatarOption[] Outfits = [new("hood", "Hoodie"), new("scarf", "Scarf"), new("sailor", "Sailor"), new("denim", "Jacket")];
    public static readonly string[] Furs = ["#FFA653", "#FFECCC", "#D69770", "#B4BECE", "#FFABB9", "#B9A5FF", "#8CDCC9", "#92C9FF"];
    public static readonly string[] Dyes = ["#55D6C2", "#FD6676", "#FFC444", "#749BFF", "#B690FF", "#96D359", "#FF97D0", "#59617C"];

    public static readonly (AvatarOption Option, Portrait Value)[] Looks =
    [
        (new("echo", "Echo"), new()),
        (new("miso", "Miso"), new("tabby", "chill", "knit", "round", "scarf", Furs[1], Dyes[1], Dyes[1])),
        (new("mochi", "Mochi"), new("bun", "wink", "flower", "none", "sailor", Furs[4], Dyes[3], Dyes[2])),
        (new("scout", "Scout"), new("cub", "bright", "frog", "none", "hood", Furs[2], Dyes[5], Dyes[5])),
        (new("orbit", "Orbit"), new("tabby", "star", "sprout", "none", "denim", Furs[5], Dyes[2], Dyes[5])),
        (new("rio", "Rio"), new("fox", "laugh", "cap", "sun", "denim", Furs[3], Dyes[3], Dyes[3])),
        (new("maple", "Maple"), new("cub", "wow", "bow", "none", "sailor", Furs[1], Dyes[1], Dyes[1])),
        (new("sage", "Sage"), new("bun", "dream", "none", "round", "scarf", Furs[6], Dyes[4]))
    ];

    public Portrait Normalized()
    {
        static string Pick(string value, AvatarOption[] choices) => choices.FirstOrDefault(c => c.Id == value)?.Id ?? choices[0].Id;
        return new(Pick(Head, Heads), Pick(Mood, Moods), Pick(Hat, Hats), Pick(Glasses, Eyewear),
            Pick(Outfit, Outfits), Furs.Contains(Fur) ? Fur : Furs[0], Dyes.Contains(Dye) ? Dye : Dyes[0],
            Dyes.Contains(HatColor) ? HatColor : Dyes[0]);
    }

    public static Portrait Shuffle(Random rng)
    {
        string Pick(AvatarOption[] choices) => choices[rng.Next(choices.Length)].Id;
        return new(Pick(Heads), Pick(Moods), Pick(Hats), Pick(Eyewear), Pick(Outfits),
            Furs[rng.Next(Furs.Length)], Dyes[rng.Next(Dyes.Length)], Dyes[rng.Next(Dyes.Length)]);
    }

    public string Encode() => string.Join(",", Head, Mood, Hat, Glasses, Outfit, Fur, Dye, HatColor);
    public static Portrait Decode(string token) => token.Split(',') is [var h, var m, var a, var g, var o, var f, var d, var c]
        ? new Portrait(h, m, a, g, o, f, d, c).Normalized() : new();
}
