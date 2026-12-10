namespace Adrians.Services;

public static class WowNewsCatalog
{
    public static IReadOnlyList<WowNewsSource> Sources { get; } =
    [
        new("wowhead", "Wowhead", "https://www.wowhead.com/news/rss/classic-series"),
        new("foreverera", "The Forever Era", "https://theforeverera.com/en/blue.xml", true),
        new("campfire", "WoW Campfire", "https://wowcampfire.com/blue-tracker/feed.xml", true),
        new("foreverinfo", "WoW Forever Info", "https://wowforeverinfo.com/blue-tracker/rss.xml", true),
        new("raiddex", "RaidDex", "https://raiddex.com/en/wow-forever/news.xml"),
        new("reddit", "r/wowforever", "https://www.reddit.com/r/wowforever/.rss")
    ];

    public static IReadOnlyList<string> Topics { get; } =
        ["Blue Posts", "Raiding", "PvP", "Paladin", "Economy", "Hotfixes"];

    // Guide sites without a verified Forever-specific RSS endpoint are links, not fabricated feeds.
    public static IReadOnlyList<WowNewsResource> Resources { get; } =
    [
        new("Warcraft Logs / Archon", "https://www.archon.gg/wow-forever",
            "Raid logs, rankings, builds og statistikk.", ["Raiding", "Paladin"]),
        new("Method", "https://www.method.gg/wow-forever",
            "Raidguidar, talents, rotations og BiS.", ["Raiding", "Paladin", "Economy"]),
        new("Icy Veins", "https://www.icy-veins.com/wow-forever/pvp-overview/",
            "PvP, Honor og ranks.", ["PvP"]),
        new("Forever Battlegrounds", "https://foreverbattlegrounds.com/guides/",
            "Battleground-strategiar, macros og gear.", ["PvP"]),
        new("Efficient Games", "https://efficient.games/wowf/patch-notes",
            "Patch notes, hotfixes og kjende feil.", ["Blue Posts", "Hotfixes"]),
        new("RaidDex", "https://raiddex.com/en/wow-forever/guides/pvp-ranks-honor",
            "PvP-ranks, rewards og gear.", ["PvP"])
    ];
}
