-- DLC item catalog for Borderlands 2 Item Pool Helper
-- Campaigns: SCARLETT, TORGUE, HAMMERLOCK, TINA, LILITH

-- ============================================================
-- SCARLETT (Captain Scarlett and Her Pirate's Booty)
-- ============================================================
CALL bl2.upsert_item('Sand Hawk', 'unique', 'smg', 'Dahl', 'Captain Scarlett DLC - quest reward "Whoops"');
CALL bl2.upsert_item('Pimpernel', 'unique', 'sniper', 'Maliwan', 'Captain Scarlett DLC - quest reward "Don''t Copy That Floppy"');
CALL bl2.upsert_item('Norfleet', 'legendary', 'launcher', 'Maliwan', 'Captain Scarlett DLC - drop from Hyperius / Vermivorous');
CALL bl2.upsert_item('Evolution', 'seraph', 'shield', 'Anshin', 'Captain Scarlett DLC - Hyperius / Master Gee');
CALL bl2.upsert_item('Actualizer', 'seraph', 'smg', 'Hyperion', 'Captain Scarlett DLC - Seraph');
CALL bl2.upsert_item('Devastator', 'seraph', 'pistol', 'Torgue', 'Captain Scarlett DLC - Master Gee');
CALL bl2.upsert_item('Tattler', 'seraph', 'smg', 'Bandit', 'Captain Scarlett DLC - Hyperius');
CALL bl2.upsert_item('Retcher', 'seraph', 'shotgun', 'Tediore', 'Captain Scarlett DLC - Hyperius');

-- ============================================================
-- TORGUE (Mr. Torgue's Campaign of Carnage)
-- ============================================================
CALL bl2.upsert_item('Slow Hand', 'e_tech', 'shotgun', 'Hyperion', 'Torgue DLC - drop from Badassasaurus Rex / Piston');
CALL bl2.upsert_item('Meteor Shower', 'seraph', 'grenade', 'Torgue', 'Torgue DLC - Seraph');
CALL bl2.upsert_item('O-Negative', 'seraph', 'grenade', 'Maliwan', 'Torgue DLC - Pyro Pete');
CALL bl2.upsert_item('Big Boom Blaster', 'seraph', 'shield', 'Torgue', 'Torgue DLC - Pyro Pete');
CALL bl2.upsert_item('Hoplite', 'seraph', 'shield', 'Pangolin', 'Torgue DLC - Pyro Pete');
CALL bl2.upsert_item('Pun-chee', 'seraph', 'shield', 'Bandit', 'Torgue DLC - Seraph');
CALL bl2.upsert_item('Sponge', 'seraph', 'shield', 'Anshin', 'Torgue DLC - Seraph');

-- ============================================================
-- HAMMERLOCK (Sir Hammerlock's Big Game Hunt)
-- ============================================================
CALL bl2.upsert_item('Twister', 'unique', 'shotgun', 'Jakobs', 'Hammerlock DLC - drop from Omnd-Omnd-Ohk');
CALL bl2.upsert_item('Rough Rider', 'unique', 'shield', 'Jakobs', 'Hammerlock DLC - drop from The Bulwark');
CALL bl2.upsert_item('Interfacer', 'seraph', 'shotgun', 'Hyperion', 'Hammerlock DLC - Voracidous the Invincible');
CALL bl2.upsert_item('Hawk Eye', 'seraph', 'sniper', 'Jakobs', 'Hammerlock DLC - Voracidous the Invincible');
CALL bl2.upsert_item('Infection', 'seraph', 'pistol', 'Maliwan', 'Hammerlock DLC - Seraph');
CALL bl2.upsert_item('Lead Storm', 'seraph', 'assault_rifle', 'Vladof', 'Hammerlock DLC - Seraph');

-- ============================================================
-- TINA (Tiny Tina's Assault on Dragon Keep)
-- ============================================================
CALL bl2.upsert_item('Grog Nozzle', 'unique', 'pistol', 'Maliwan', 'Tina DLC - mission item "The Beard Makes the Man"');
CALL bl2.upsert_item('Chain Lightning', 'legendary', 'grenade', 'Maliwan', 'Tina DLC - drop from Badass Sorcerers');
CALL bl2.upsert_item('Fire Storm', 'legendary', 'grenade', 'Maliwan', 'Tina DLC - drop from Badass Fire Mages');
CALL bl2.upsert_item('Magic Missile', 'rare', 'grenade', 'Maliwan', 'Tina DLC - drop from Wizards');
CALL bl2.upsert_item('Ogre', 'legendary', 'assault_rifle', 'Torgue', 'Tina DLC - drop from Warlord Slog');
CALL bl2.upsert_item('Blockade', 'seraph', 'shield', 'Anshin', 'Tina DLC - Ancient Dragons of Destruction');
CALL bl2.upsert_item('Omen', 'seraph', 'shotgun', 'Tediore', 'Tina DLC - Ancient Dragons of Destruction');
CALL bl2.upsert_item('Stinger', 'seraph', 'pistol', 'Vladof', 'Tina DLC - Ancient Dragons of Destruction');
CALL bl2.upsert_item('Seeker', 'seraph', 'assault_rifle', 'Torgue', 'Tina DLC - Seraph');

-- ============================================================
-- LILITH (Commander Lilith & the Fight for Sanctuary)
-- ============================================================
CALL bl2.upsert_item('Peak Opener', 'effervescent', 'assault_rifle', 'Torgue', 'Lilith DLC - Haderax the Invincible');
CALL bl2.upsert_item('Easy Mode', 'effervescent', 'shield', 'Pangolin', 'Lilith DLC - Haderax the Invincible');
CALL bl2.upsert_item('Hard Carry', 'effervescent', 'relic', 'Eridian', 'Lilith DLC - Haderax the Invincible');
CALL bl2.upsert_item('Toothpick', 'effervescent', 'assault_rifle', 'Dahl', 'Lilith DLC - Sand Worms');
CALL bl2.upsert_item('Retainer', 'effervescent', 'shield', 'Tediore', 'Lilith DLC - Sand Worms');
CALL bl2.upsert_item('Mouthwash', 'effervescent', 'relic', 'Eridian', 'Lilith DLC - Mission / Haderax');
CALL bl2.upsert_item('World Burn', 'effervescent', 'launcher', 'Torgue', 'Lilith DLC - Lt. Bolson');
CALL bl2.upsert_item('Electric Chair', 'effervescent', 'grenade', 'Vladof', 'Lilith DLC - Uranus Bot');
CALL bl2.upsert_item('Antifection', 'effervescent', 'grenade', 'Vladof', 'Lilith DLC - Cassius');
CALL bl2.upsert_item('Amigo Sincero', 'legendary', 'sniper', 'Jakobs', 'Lilith DLC - Legendary');

