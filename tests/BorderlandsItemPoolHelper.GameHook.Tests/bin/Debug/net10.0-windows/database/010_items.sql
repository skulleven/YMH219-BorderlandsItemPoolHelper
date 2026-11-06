-- Item catalog (base game). DLC items: see task D-2 in .gemini/PROJECT_OUTLINE.md.
-- manufacturer NULL = varies / not yet confirmed.

-- Legendary weapons
CALL bl2.upsert_item('Hornet',            'legendary', 'pistol',        'Dahl');
CALL bl2.upsert_item('Unkempt Harold',    'legendary', 'pistol',        'Torgue');
CALL bl2.upsert_item('Infinity',          'legendary', 'pistol',        'Vladof');
CALL bl2.upsert_item('Gub',               'legendary', 'pistol',        'Bandit');
CALL bl2.upsert_item('Maggie',            'legendary', 'pistol',        'Jakobs');
CALL bl2.upsert_item('Hellfire',          'legendary', 'smg',           'Maliwan');
CALL bl2.upsert_item('Baby Maker',        'legendary', 'smg',           'Tediore');
CALL bl2.upsert_item('Bitch',             'legendary', 'smg',           'Hyperion');
CALL bl2.upsert_item('Slagga',            'legendary', 'smg',           'Bandit');
CALL bl2.upsert_item('Emperor',           'legendary', 'smg',           'Dahl');
CALL bl2.upsert_item('Sledge''s Shotgun', 'legendary', 'shotgun',       'Bandit');
CALL bl2.upsert_item('Striker',           'legendary', 'shotgun',       'Jakobs');
CALL bl2.upsert_item('Deliverance',       'legendary', 'shotgun',       'Tediore');
CALL bl2.upsert_item('Conference Call',   'legendary', 'shotgun',       'Hyperion');
CALL bl2.upsert_item('Flakker',           'legendary', 'shotgun',       'Torgue');
CALL bl2.upsert_item('Veruc',             'legendary', 'assault_rifle', 'Bandit');
CALL bl2.upsert_item('Lyuda',             'legendary', 'sniper',        'Vladof');
CALL bl2.upsert_item('Skullmasher',       'legendary', 'sniper',        'Jakobs');
CALL bl2.upsert_item('Invader',           'legendary', 'sniper',        'Hyperion');
CALL bl2.upsert_item('Pitchfork',         'legendary', 'sniper',        'Dahl');
CALL bl2.upsert_item('Volcano',           'legendary', 'sniper',        'Maliwan');
CALL bl2.upsert_item('Nukem',             'legendary', 'launcher',      'Torgue');

-- Legendary gear
CALL bl2.upsert_item('The Sham',          'legendary', 'shield',        'Vladof');
CALL bl2.upsert_item('The Bee',           'legendary', 'shield',        'Hyperion');
CALL bl2.upsert_item('The Cradle',        'legendary', 'shield',        'Tediore');
CALL bl2.upsert_item('The Transformer',   'legendary', 'shield',        NULL);
CALL bl2.upsert_item('Impaler',           'legendary', 'shield',        NULL);
CALL bl2.upsert_item('Bonus Package',     'legendary', 'grenade',       NULL);
CALL bl2.upsert_item('Rolling Thunder',   'legendary', 'grenade',       NULL);

-- Notable uniques (not shown by default overlay filter, kept for completeness)
CALL bl2.upsert_item('KerBlaster',             'unique', 'assault_rifle', 'Torgue');
CALL bl2.upsert_item('Thunderball Fists',      'unique', 'pistol',        NULL);
CALL bl2.upsert_item('Fastball',               'unique', 'grenade',       NULL);
CALL bl2.upsert_item('Logan''s Gun',           'unique', 'pistol',        'Hyperion');
CALL bl2.upsert_item('Pyrophobia',             'unique', 'launcher',      'Maliwan');
CALL bl2.upsert_item('Hide of Terramorphous',  'unique', 'shield',        NULL);
CALL bl2.upsert_item('Breath of Terramorphous','unique', 'grenade',       NULL);
CALL bl2.upsert_item('Blood of Terramorphous', 'unique', 'relic',         NULL);
CALL bl2.upsert_item('Teeth of Terramorphous', 'unique', 'shotgun',       'Bandit');

