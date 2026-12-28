using System.Text.Json;
using UltimateFlea.Configs;
using UltimateFlea.Util;

namespace UltimateFlea.Presets;

/// <summary>
/// Built-in presets. The JSON is embedded instead of shipped as files under config/: a preset
/// is part of the mod's code, not user data, so it can never be missing, stale or half-deployed.
/// </summary>
/// <remarks>
/// Built once from a static initialiser and never mutated afterwards, so Kestrel threads can read
/// it without any locking. Category ids are the item-tree parents (items.json "_parent"), the same
/// ids PoolManager and EconomyEngine match on, not handbook category ids.
/// A preset replaces each config it targets as a whole, except those listed in Partial (merged key by key);
/// configs it does not target are untouched.
/// </remarks>
public static class PresetCatalog
{
    public const string ModdedItemsPresetId = "modded_items_flea";

    public static IReadOnlyList<PresetDefinition> All { get; } = Build().Select(CompleteMode).ToArray();

    public static PresetDefinition? Find(string id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    // Every economy mode owns the same settings. Resolve omitted fields against
    // typed defaults once, never against the mode the player used previously.
    private static PresetDefinition CompleteMode(PresetDefinition def)
    {
        if (def.Kind != PresetKind.Static) return def;
        var vanilla = def.Id == "vanilla_flat";
        var live = def.Id == "live_clean";
        JsonElement Section<T>(string name, T fallback) where T : class
        {
            var value = def.Configs!.TryGetValue(name, out var raw)
                ? raw.Deserialize<T>(JsonFileStore.Config) ?? fallback : fallback;
            return JsonSerializer.SerializeToElement(value, JsonFileStore.Config);
        }

        var configs = new Dictionary<string, JsonElement>
        {
            ["pool"] = Section("pool", new PoolConfig()),
            ["pricing"] = Section("pricing", new PricingConfig()),
            ["economy"] = Section("economy", new EconomyConfig { Wipe = new() { Enabled = false } }),
            ["events"] = Section("events", new EventsConfig { Enabled = false, Events = [] }),
            ["trends"] = Section("trends", new TrendsConfig()),
            ["mod"] = JsonSerializer.SerializeToElement(new
            {
                enablePoolManager = !vanilla,
                enablePricing = !vanilla,
                enableEconomy = !vanilla && !live,
                priceSource = vanilla ? "spt" : live ? "tarkovdev" : "local",
                liveFlea = live,
                preserveBasePrices = !vanilla,
                disableTraderPriceFloor = false,
                offerSpread = live ? "live" : "spt",
                playerOffersOnly = false,
            }),
        };
        return def with { Configs = configs, Targets = configs.Keys.ToArray(), Partial = ["mod"] };
    }

    public static string? ActiveId(ConfigManager manager)
    {
        var current = All.First(p => p.Kind == PresetKind.Static).Targets.ToDictionary(
            name => name, name => JsonSerializer.SerializeToElement(manager.GetConfigObject(name), JsonFileStore.Config));
        return All.FirstOrDefault(p => p.Kind == PresetKind.Static && p.Configs!.All(pair =>
            pair.Key == "mod"
                ? pair.Value.EnumerateObject().All(field => current["mod"].TryGetProperty(field.Name, out var value)
                    && JsonElement.DeepEquals(value, field.Value))
                : JsonElement.DeepEquals(current[pair.Key], pair.Value)))?.Id;
    }

    private static JsonElement Json(string raw)
    {
        using var doc = JsonDocument.Parse(raw);
        return doc.RootElement.Clone();
    }

    private static PresetDefinition Static(
        string id,
        LocalizedText name,
        LocalizedText description,
        string[] tags,
        Dictionary<string, string> configs) =>
        new(id, name, description, tags, [], PresetKind.Static,
            configs.ToDictionary(kv => kv.Key, kv => Json(kv.Value), StringComparer.Ordinal));

    private const string NeutralWipe = """{"enabled":false,"startLengthDays":14,"startMultiplier":1.0}""";

    private static IReadOnlyList<PresetDefinition> Build() =>
    [
        Static("vanilla_flat",
            new("Vanilla SPT", "Ванила SPT", "原版 SPT"),
            new("SPT controls prices and availability. Market simulation and wipe bonuses are off.",
                "Цены и доступность предметов определяет SPT. Симуляция рынка и наценки начала вайпа отключены.",
                "由 SPT 决定价格和物品供应，关闭市场模拟和新档加价。"),
            ["market"],
            new()
            {
                ["pool"] = """{"mode":"blacklist","add":[],"remove":[],"addCategories":[],"removeCategories":[]}""",
                ["pricing"] = """{"globalMultiplier":1.0,"fixedPrices":{},"itemMultipliers":{},"categoryMultipliers":{}}""",
                ["economy"] = $$"""{"simIntervalMinutes":120,"demandPerBuy":0.0,"supplyPerSell":0.0,"priceElasticity":0.0,"decayPerTick":0.2,"settleSpeed":0.5,"noise":0.0,"minPriceFactor":0.95,"maxPriceFactor":1.05,"wipe":{{NeutralWipe}}}""",
            }),

        Static("casual_cheap",
            new("Casual / cheap flea", "Казуальный / дешёвая барахолка", "休闲／低价跳蚤市场"),
            new("Every item stays available and prices are about a quarter lower, with a gentle market.",
                "Доступны все предметы, цены примерно на четверть ниже базовых, рынок спокойный.",
                "所有物品均可购买，价格比基准价低约四分之一，市场波动较小。"),
            ["market", "pricing"],
            new()
            {
                ["pricing"] = """{"globalMultiplier":0.75,"fixedPrices":{},"itemMultipliers":{},"categoryMultipliers":{}}""",
                ["economy"] = $$"""{"simIntervalMinutes":60,"demandPerBuy":0.02,"supplyPerSell":0.03,"priceElasticity":0.2,"decayPerTick":0.12,"settleSpeed":0.15,"noise":0.02,"minPriceFactor":0.6,"maxPriceFactor":1.4,"wipe":{{NeutralWipe}}}""",
            }),

        // Removes keycards, armor plates, sniper rifles, machine guns and special items.
        Static("hardcore_scarce",
            new("Hardcore", "Хардкор", "硬核／物资短缺"),
            new("Removes keycards, armor plates, sniper rifles, machine guns and special items from the flea, raises prices and adds a strong early-wipe premium (works best with the local price source).",
                "Убирает с барахолки ключ-карты, бронеплиты, снайперские винтовки, пулемёты и спецпредметы, поднимает цены и добавляет сильную наценку в начале вайпа (лучше с локальным источником цен).",
                "从跳蚤市场移除门禁卡、防弹插板、狙击步枪、机枪和特殊物品，提高整体价格，并在新档初期大幅加价。建议搭配本地价格源使用。"),
            ["market", "pool", "pricing"],
            new()
            {
                ["pool"] = """{"mode":"blacklist","add":[],"remove":[],"addCategories":[],"removeCategories":["5c164d2286f774194c5e69fa","644120aa86ffbe10ee032b6f","5447b6254bdc2dc3278b4568","5447bed64bdc2d97278b4568","5447e0e74bdc2d3c308b4567"]}""",
                ["pricing"] = """{"globalMultiplier":1.35,"fixedPrices":{},"itemMultipliers":{},"categoryMultipliers":{"5485a8684bdc2da71d8b4567":1.5,"543be5cb4bdc2deb348b4568":1.5,"5448e54d4bdc2dcc718b4568":1.4,"5448f3a64bdc2d60728b456a":1.5,"5448f3ac4bdc2dce718b4569":1.3,"5448f39d4bdc2d0a728b4568":1.3,"5c99f98d86f7745c314214b3":1.5}}""",
                ["economy"] = """{"simIntervalMinutes":60,"demandPerBuy":0.05,"supplyPerSell":0.02,"priceElasticity":0.5,"decayPerTick":0.05,"settleSpeed":0.08,"noise":0.04,"minPriceFactor":0.9,"maxPriceFactor":3.0,"wipe":{"enabled":true,"startLengthDays":21,"startMultiplier":2.5}}""",
            }),

        Static("volatile_market",
            new("Volatile market", "Волатильный рынок", "动荡市场"),
            new("Prices react hard to trading and noise, and swing quickly.",
                "Цены сильно реагируют на сделки и шум и быстро колеблются.",
                "交易和随机扰动对价格影响很大，价格会迅速涨跌。"),
            ["market"],
            new()
            {
                ["economy"] = """{"simIntervalMinutes":30,"demandPerBuy":0.08,"supplyPerSell":0.08,"priceElasticity":0.9,"decayPerTick":0.05,"settleSpeed":0.25,"noise":0.08,"minPriceFactor":0.4,"maxPriceFactor":3.5,"wipe":{"enabled":true,"startLengthDays":14,"startMultiplier":1.8}}""",
            }),

        Static("stable_market",
            new("Stable market", "Стабильный рынок", "稳定市场"),
            new("Low reaction to trades and little noise; prices barely drift.",
                "Слабая реакция на сделки и почти нет шума; цены почти не дрейфуют.",
                "交易对价格影响较小，随机扰动也很少，价格基本保持稳定。"),
            ["market"],
            new()
            {
                ["economy"] = """{"simIntervalMinutes":120,"demandPerBuy":0.01,"supplyPerSell":0.01,"priceElasticity":0.1,"decayPerTick":0.15,"settleSpeed":0.2,"noise":0.01,"minPriceFactor":0.85,"maxPriceFactor":1.3,"wipe":{"enabled":true,"startLengthDays":14,"startMultiplier":1.3}}""",
            }),

        // maxPriceFactor is raised so the 3.0x bump is not clipped by the default 2.0 cap.
        Static("early_wipe",
            new("Early wipe", "Начало вайпа", "新档初期"),
            new("A long, strong price premium at the start of a wipe that fades over a month. Works best with the local price source.",
                "Долгая и сильная наценка в начале вайпа, спадающая за месяц. Лучше всего работает с локальным источником цен.",
                "新档初期价格大幅上涨，额外加价在一个月内逐步消退。建议搭配本地价格源使用。"),
            ["market"],
            new()
            {
                ["economy"] = """{"simIntervalMinutes":60,"demandPerBuy":0.03,"supplyPerSell":0.03,"priceElasticity":0.3,"decayPerTick":0.08,"settleSpeed":0.1,"noise":0.03,"minPriceFactor":0.7,"maxPriceFactor":4.0,"wipe":{"enabled":true,"startLengthDays":30,"startMultiplier":3.0}}""",
            }),

        Static("barter_friendly",
            new("Barter-friendly", "Выгодный лут", "以物易物更划算"),
            new("Barter goods, keys and electronics are worth more; guns and ammo slightly less. Replaces the pricing config.",
                "Бартер, ключи и электроника ценятся выше, оружие и патроны чуть дешевле. Заменяет настройки цен.",
                "易货物品、钥匙和电子产品价格上涨，枪械和弹药价格略有下降。替换定价配置。"),
            ["pricing"],
            new()
            {
                ["pricing"] = """{"globalMultiplier":1.0,"fixedPrices":{},"itemMultipliers":{},"categoryMultipliers":{"57864a66245977548f04a81f":1.3,"57864a3d24597754843f8721":1.3,"57864c8c245977548867e7f1":1.25,"590c745b86f7743cc433c5f2":1.2,"5c99f98d86f7745c314214b3":1.25,"5485a8684bdc2da71d8b4567":0.9,"5447b5f14bdc2d61278b4567":0.9}}""",
            }),

        // Every multiplier is an estimate of a plausible wipe
        // shape; no real price history was available. Worst-case stack, checked by hand: keys at day 0
        // are 1.3 (wipe) x 1.5 (event) x 1.155 (two trends at peak) = 2.25, 3.26 with saturated
        // pressure (x1.45), below maxPriceFactor 3.5. Lowest stack is a pre-wipe sale on armor plates,
        // 0.75 x 0.95 x 0.55 = 0.39, above minPriceFactor 0.35. No category carries two events at once.
        // trends.enabled defaults to false in the model, so the JSON sets it true explicitly.
        Static("live_tarkov",
            new("Wipe cycle", "Цикл вайпа", "拟真塔科夫（删档周期）"),
            new("A 120-day wipe model with early-wipe shortages, a supply glut after the flea opens, mid-wipe ammo and armor inflation and a pre-wipe trader sale. The multipliers are estimates of a typical wipe shape, not real Tarkov price data, and no market history is replayed. Replaces your economy, events and trends configs; best with the local price source.",
                "Модель вайпа на 120 дней: дефицит в начале, избыток после открытия барахолки, рост цен на патроны и броню в середине и распродажа торговцев перед вайпом. Множители представляют собой оценку типичной формы вайпа, а не реальные цены Таркова, и история рынка не воспроизводится. Заменяет ваши настройки economy, events и trends; лучше с локальным источником цен.",
                "模拟 120 天的删档周期。新档初期物资短缺，跳蚤市场开放后供过于求，中期弹药和护甲涨价，删档前商人打折促销。倍率根据典型的市场走势估算，未使用塔科夫的真实价格数据，也不会重现历史行情。替换经济、事件和趋势配置。建议搭配本地价格源使用。"),
            ["market", "events", "trends"],
            new()
            {
                ["economy"] = """{"simIntervalMinutes":60,"demandPerBuy":0.03,"supplyPerSell":0.03,"priceElasticity":0.4,"decayPerTick":0.08,"settleSpeed":0.15,"noise":0.05,"minPriceFactor":0.35,"maxPriceFactor":3.5,"wipe":{"enabled":true,"startLengthDays":21,"startMultiplier":1.3}}""",
                ["events"] = """
                    {"enabled":true,"events":[
                    {"id":"early_hideout_barter","startDay":0,"endDay":14,"multiplier":1.35,"categories":["57864bb7245977548b3b66c2","57864ada245977548638de91","57864c322459775490116fbf","57864ee62459775490116fc1","57864e4c24597754843f8723"],"items":[]},
                    {"id":"hideout_barter_tail","startDay":14,"endDay":30,"multiplier":1.12,"categories":["57864bb7245977548b3b66c2","57864ada245977548638de91","57864c322459775490116fbf","57864ee62459775490116fc1","57864e4c24597754843f8723"],"items":[]},
                    {"id":"early_meds_shortage","startDay":0,"endDay":14,"multiplier":1.3,"categories":["5448f3ac4bdc2dce718b4569","5448f39d4bdc2d0a728b4568","5448f3a14bdc2d27728b4569","5448f3a64bdc2d60728b456a","57864c8c245977548867e7f1"],"items":[]},
                    {"id":"meds_tail","startDay":14,"endDay":35,"multiplier":1.1,"categories":["5448f3ac4bdc2dce718b4569","5448f39d4bdc2d0a728b4568","5448f3a14bdc2d27728b4569","5448f3a64bdc2d60728b456a"],"items":[]},
                    {"id":"early_food_drink","startDay":0,"endDay":10,"multiplier":1.2,"categories":["5448e8d04bdc2ddf718b4569","5448e8d64bdc2dce718b4568"],"items":[]},
                    {"id":"early_ammo_scarcity","startDay":0,"endDay":14,"multiplier":1.15,"categories":["5485a8684bdc2da71d8b4567","543be5cb4bdc2deb348b4568"],"items":[]},
                    {"id":"early_quest_keys","startDay":0,"endDay":10,"multiplier":1.5,"categories":["5c99f98d86f7745c314214b3"],"items":[]},
                    {"id":"quest_keys_tail","startDay":10,"endDay":30,"multiplier":1.2,"categories":["5c99f98d86f7745c314214b3"],"items":[]},
                    {"id":"flea_unlock_supply_flood","startDay":19,"endDay":40,"multiplier":0.92,"categories":["57864a66245977548f04a81f","57864a3d24597754843f8721","590c745b86f7743cc433c5f2","5448e8d04bdc2ddf718b4569","5448e8d64bdc2dce718b4568"],"items":[]},
                    {"id":"late_wipe_supply_glut","startDay":40,"endDay":105,"multiplier":0.88,"categories":["57864a66245977548f04a81f","57864a3d24597754843f8721","590c745b86f7743cc433c5f2","5448e8d04bdc2ddf718b4569","5448e8d64bdc2dce718b4568"],"items":[]},
                    {"id":"midwipe_ammo_armor_inflation","startDay":30,"endDay":105,"multiplier":1.12,"categories":["5485a8684bdc2da71d8b4567","644120aa86ffbe10ee032b6f"],"items":[]},
                    {"id":"content_patch_keys","startDay":45,"endDay":52,"multiplier":1.25,"categories":["5c99f98d86f7745c314214b3","5c164d2286f774194c5e69fa"],"items":[]},
                    {"id":"festive_event_gear","startDay":90,"endDay":104,"multiplier":1.15,"categories":["5a341c4086f77401f2541505","5a341c4686f77469e155819e"],"items":[]},
                    {"id":"pre_wipe_trader_sale","startDay":105,"endDay":120,"multiplier":0.75,"categories":["5485a8684bdc2da71d8b4567","543be5cb4bdc2deb348b4568","5448e54d4bdc2dcc718b4568","644120aa86ffbe10ee032b6f","5448e5284bdc2dcb718b4567","5448f3ac4bdc2dce718b4569","5448f39d4bdc2d0a728b4568","5448f3a64bdc2d60728b456a","5448e8d04bdc2ddf718b4569","5448e8d64bdc2dce718b4568"],"items":[]}
                    ]}
                    """,
                ["trends"] = """
                    {"enabled":true,"trends":[
                    {"category":"5485a8684bdc2da71d8b4567","periodDays":7,"amplitude":0.04,"phase":0.0},
                    {"category":"5448f3ac4bdc2dce718b4569","periodDays":7,"amplitude":0.04,"phase":1.0},
                    {"category":"5448f39d4bdc2d0a728b4568","periodDays":7,"amplitude":0.04,"phase":1.0},
                    {"category":"5c99f98d86f7745c314214b3","periodDays":7,"amplitude":0.05,"phase":2.0},
                    {"category":"5c99f98d86f7745c314214b3","periodDays":45,"amplitude":0.10,"phase":0.0},
                    {"category":"5c164d2286f774194c5e69fa","periodDays":45,"amplitude":0.10,"phase":0.0},
                    {"category":"57864a66245977548f04a81f","periodDays":30,"amplitude":0.06,"phase":0.5},
                    {"category":"57864a3d24597754843f8721","periodDays":30,"amplitude":0.06,"phase":0.5},
                    {"category":"590c745b86f7743cc433c5f2","periodDays":30,"amplitude":0.06,"phase":0.5},
                    {"category":"57864bb7245977548b3b66c2","periodDays":30,"amplitude":0.06,"phase":0.5},
                    {"category":"5448e54d4bdc2dcc718b4568","periodDays":30,"amplitude":0.05,"phase":3.0},
                    {"category":"644120aa86ffbe10ee032b6f","periodDays":30,"amplitude":0.05,"phase":3.0}
                    ]}
                    """,
            }),

        Static("live_clean",
            new("Live prices", "Цены tarkov.dev", "实时价格"),
            new("Use tarkov.dev prices and offer ranges without simulated demand, events or wipe bonuses.",
                "Цены и разброс предложений берутся с tarkov.dev. Симуляция спроса, события и наценки вайпа отключены.",
                "采用 tarkov.dev 的价格及报价范围，关闭需求模拟、事件和新档加价。"),
            ["market"],
            new()) with { ResetsData = true },

        // No ids on purpose: item ids are specific to each mod release, so the TPL set is computed
        // from the live server when the preset is shown or applied (see ModdedItemsDetector).
        new(ModdedItemsPresetId,
            new("Modded items on the flea", "Предметы из модов на барахолке", "在跳蚤市场出售模组物品"),
            new("Forces every tradable item added by your installed mods onto the flea, including items the mod itself marked as not sellable there. Quest items, containers, unsaleable items and items without a price are skipped. The items are added to your current pool config and nothing is removed.",
                "Принудительно добавляет на барахолку все торгуемые предметы, которые добавили установленные у вас моды, в том числе те, что сам мод пометил как непродаваемые на ней. Квестовые предметы, контейнеры, непродаваемые предметы и предметы без цены пропускаются. Предметы добавляются в ваш текущий пул, ничего не удаляется.",
                "强制将已安装模组添加的所有可交易物品上架到跳蚤市场，包括模组禁止在跳蚤市场出售的物品。跳过任务物品、容器、无法出售或没有价格的物品。仅向当前物品池添加物品，保留已有物品。"),
            ["pool", "mods"],
            [],
            PresetKind.Dynamic,
            null)
        {
            Targets = ["pool"],
        },
    ];
}
