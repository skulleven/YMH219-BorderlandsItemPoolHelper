namespace BorderlandsItemPoolHelper.Core;

public enum Rarity { Common, Uncommon, Rare, Epic, ETech, Unique, Legendary, Seraph, Pearlescent, Effervescent }
public enum ItemType { Pistol, Smg, Shotgun, AssaultRifle, Sniper, Launcher, Shield, Grenade, Relic, ClassMod }
public enum EnemyKind { StoryBoss, MiniBoss, Named, RaidBoss, RareSpawn }
public enum Verification { Unverified, CommunityEstimate, Verified }

public sealed record DropEntry(int ItemId, string ItemName, Rarity Rarity, ItemType ItemType, string? Manufacturer, int EnemyId, string EnemyName, EnemyKind EnemyKind, string MapCode, string LocationName, decimal PoolDropChance, decimal ItemDropChance, Verification Verification);

public sealed record GameLocation(string MapCode, DateTimeOffset DetectedAt);

public enum GameHookStatus { WaitingForProcess, Attached, ResolvingSymbols, Ready, Faulted, ProcessExited }

