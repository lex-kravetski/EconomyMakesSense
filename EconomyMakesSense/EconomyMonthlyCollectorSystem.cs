using System;
using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Game;
using Game.City;
using Game.Economy;
using Game.Prefabs;
using Game.Simulation;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;

namespace EconomyMakesSense
{
    // Captures raw increments before CityProductionStatisticSystem drains its queues and accumulators.
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(CityProductionStatisticSystem))]
    public sealed partial class EconomyMonthlyCollectorSystem : GameSystemBase
    {
        private int m_MonthKey = -1;
        private int m_LastMonthKey = -1;
        private readonly Dictionary<Resource, EconomyMonthlyResourceTotals> m_Current = new Dictionary<Resource, EconomyMonthlyResourceTotals>();
        private readonly Dictionary<Resource, EconomyMonthlyResourceTotals> m_Last = new Dictionary<Resource, EconomyMonthlyResourceTotals>();
        private readonly Dictionary<long, int> m_CurrentInputs = new Dictionary<long, int>();
        private readonly Dictionary<long, int> m_LastInputs = new Dictionary<long, int>();
        private readonly Dictionary<Resource, EconomyMonthlyCatalogSnapshot> m_CurrentCatalog = new Dictionary<Resource, EconomyMonthlyCatalogSnapshot>();
        private readonly Dictionary<Resource, EconomyMonthlyCatalogSnapshot> m_LastCatalog = new Dictionary<Resource, EconomyMonthlyCatalogSnapshot>();
        private EntityQuery m_IndustrialStockQuery;
        private EntityQuery m_WarehouseStockQuery;
        private EntityQuery m_RetailStockQuery;
        private EntityQuery m_CargoTerminalStockQuery;
        private EntityQuery m_TradeCostQuery;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_IndustrialStockQuery = GetEntityQuery(ComponentType.ReadOnly<Game.Companies.IndustrialCompany>(), ComponentType.ReadOnly<Game.Economy.Resources>(), ComponentType.Exclude<Game.Companies.StorageCompany>(), ComponentType.Exclude<Game.Common.Deleted>(), ComponentType.Exclude<Game.Tools.Temp>());
            m_WarehouseStockQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Game.Companies.StorageCompany>(), ComponentType.ReadOnly<Game.Economy.Resources>() },
                None = new[] { ComponentType.ReadOnly<Game.Objects.OutsideConnection>(), ComponentType.ReadOnly<Game.Buildings.CargoTransportStation>(), ComponentType.ReadOnly<Game.Common.Deleted>(), ComponentType.ReadOnly<Game.Tools.Temp>() }
            });
            m_RetailStockQuery = GetEntityQuery(ComponentType.ReadOnly<Game.Companies.CommercialCompany>(), ComponentType.ReadOnly<Game.Economy.Resources>(), ComponentType.Exclude<Game.Common.Deleted>(), ComponentType.Exclude<Game.Tools.Temp>());
            m_CargoTerminalStockQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Game.Buildings.CargoTransportStation>(), ComponentType.ReadOnly<Game.Economy.Resources>() },
                None = new[] { ComponentType.ReadOnly<Game.Objects.OutsideConnection>(), ComponentType.ReadOnly<Game.Common.Deleted>(), ComponentType.ReadOnly<Game.Tools.Temp>() }
            });
            m_TradeCostQuery = GetEntityQuery(ComponentType.ReadOnly<Game.Companies.TradeCost>());
        }

        public override int GetUpdateInterval(SystemUpdatePhase phase) => CityProductionStatisticSystem.kUpdatesPerDay == 0 ? 8192 : 262144 / CityProductionStatisticSystem.kUpdatesPerDay;

        protected override void OnUpdate()
        {
            TimeSystem timeSystem = World.GetExistingSystemManaged<TimeSystem>();
            CitySystem citySystem = World.GetExistingSystemManaged<CitySystem>();
            if (timeSystem == null || citySystem == null || !EntityManager.Exists(citySystem.City))
                return;

            DateTime date = timeSystem.GetCurrentDateTime();
            int monthKey = date.Year * 12 + date.Month;
            if (m_MonthKey < 0)
                LoadSavedTotals(citySystem.City, monthKey);
            if (monthKey != m_MonthKey)
            {
                m_Last.Clear();
                foreach (KeyValuePair<Resource, EconomyMonthlyResourceTotals> pair in m_Current)
                    m_Last[pair.Key] = pair.Value;
                m_LastInputs.Clear();
                foreach (KeyValuePair<long, int> pair in m_CurrentInputs)
                    m_LastInputs[pair.Key] = pair.Value;
                m_LastCatalog.Clear();
                foreach (KeyValuePair<Resource, EconomyMonthlyCatalogSnapshot> pair in m_CurrentCatalog)
                    m_LastCatalog[pair.Key] = pair.Value;
                m_LastMonthKey = m_MonthKey;
                m_Current.Clear();
                m_CurrentInputs.Clear();
                m_CurrentCatalog.Clear();
                m_MonthKey = monthKey;
            }

            CityProductionStatisticSystem statistics = World.GetExistingSystemManaged<CityProductionStatisticSystem>();
            if (statistics == null)
                return;

            JobHandle queueDependencies;
            NativeQueue<CityProductionStatisticSystem.CompanyProcessingEvent> queue = statistics.GetConsumptionQueue(out queueDependencies);
            queueDependencies.Complete();
            using (NativeArray<CityProductionStatisticSystem.CompanyProcessingEvent> events = queue.ToArray(Allocator.Temp))
            {
                foreach (CityProductionStatisticSystem.CompanyProcessingEvent item in events)
                {
                    Add(item.m_Produce, production: Math.Abs(item.m_ProduceAmount));
                    Add(item.m_Consume1, material: Math.Abs(item.m_Consume1Amount));
                    Add(item.m_Consume2, material: Math.Abs(item.m_Consume2Amount));
                    AddInput(item.m_Produce, item.m_Consume1, Math.Abs(item.m_Consume1Amount));
                    AddInput(item.m_Produce, item.m_Consume2, Math.Abs(item.m_Consume2Amount));
                }
            }

            NativeArray<int> citizenAccumulator = statistics.GetCityResourceUsageAccumulator(CityProductionStatisticSystem.CityResourceUsage.Consumer.Citizens, out JobHandle citizenDependencies);
            NativeArray<int> tradeAccumulator = statistics.GetCityResourceUsageAccumulator(CityProductionStatisticSystem.CityResourceUsage.Consumer.ImportExport, out JobHandle tradeDependencies);
            JobHandle.CombineDependencies(citizenDependencies, tradeDependencies).Complete();
            foreach (Resource resource in Enum.GetValues(typeof(Resource)))
            {
                int resourceIndex = EconomyUtils.GetResourceIndex(resource);
                if (resourceIndex < 0 || resourceIndex >= citizenAccumulator.Length || resourceIndex >= tradeAccumulator.Length)
                    continue;
                int citizenUse = citizenAccumulator[resourceIndex];
                int tradeFlow = tradeAccumulator[resourceIndex];
                if (citizenUse != 0)
                    Add(resource, retail: Math.Abs(citizenUse));
                // TradeSystem adds a negative accumulator value when it replenishes a city's stock (import).
                if (tradeFlow < 0)
                    Add(resource, imports: -tradeFlow);
                else if (tradeFlow > 0)
                    Add(resource, exports: tradeFlow);
            }

            var industrialStock = new Dictionary<Resource, int>();
            var warehouseStock = new Dictionary<Resource, int>();
            var retailStock = new Dictionary<Resource, int>();
            var cargoStock = new Dictionary<Resource, int>();
            AccumulateStoredResources(m_IndustrialStockQuery, industrialStock);
            AccumulateStoredResources(m_WarehouseStockQuery, warehouseStock);
            AccumulateStoredResources(m_RetailStockQuery, retailStock);
            AccumulateStoredResources(m_CargoTerminalStockQuery, cargoStock);
            ResourceSystem resourceSystem = World.GetExistingSystemManaged<ResourceSystem>();
            if (resourceSystem != null)
            {
                Dictionary<Resource, float> buyCosts = GetAverageTradeCosts(false);
                Dictionary<Resource, float> sellCosts = GetAverageTradeCosts(true);
                ResourcePrefabs prefabs = resourceSystem.GetPrefabs();
                foreach (Resource resource in Enum.GetValues(typeof(Resource)))
                {
                    if (resource == Resource.NoResource || resource == Resource.All || resource == Resource.Last)
                        continue;
                    Entity prefab = prefabs[resource];
                    if (prefab == Entity.Null || !EntityManager.Exists(prefab) || !EntityManager.HasComponent<ResourceData>(prefab))
                        continue;
                    ResourceData data = EntityManager.GetComponentData<ResourceData>(prefab);
                    warehouseStock.TryGetValue(resource, out int warehouse);
                    industrialStock.TryGetValue(resource, out int industry);
                    retailStock.TryGetValue(resource, out int retailStores);
                    cargoStock.TryGetValue(resource, out int cargo);
                    buyCosts.TryGetValue(resource, out float buyCost);
                    sellCosts.TryGetValue(resource, out float sellCost);
                    AddCatalogSample(resource, data.m_Price.x, data.m_Price.y, buyCost, sellCost, warehouse, industry, retailStores, cargo);
                }
            }

            SaveTotals(citySystem.City);
        }

        private void LoadSavedTotals(Entity city, int currentMonthKey)
        {
            m_MonthKey = currentMonthKey;
            if (!EntityManager.HasBuffer<EconomyMonthlyResourceTotals>(city))
                return;
            DynamicBuffer<EconomyMonthlyResourceTotals> buffer = EntityManager.GetBuffer<EconomyMonthlyResourceTotals>(city, true);
            foreach (EconomyMonthlyResourceTotals saved in buffer)
            {
                if (saved.currentMonthKey == currentMonthKey)
                {
                    m_Current[saved.resource] = saved.Current;
                }
                else if (saved.currentMonthKey == currentMonthKey - 1)
                {
                    m_LastMonthKey = saved.currentMonthKey;
                    m_Last[saved.resource] = saved.Current;
                }
                if (saved.lastMonthKey == currentMonthKey - 1)
                {
                    m_LastMonthKey = saved.lastMonthKey;
                    m_Last[saved.resource] = saved.Last;
                }
            }
            if (EntityManager.HasBuffer<EconomyMonthlyProductionInput>(city))
            {
                DynamicBuffer<EconomyMonthlyProductionInput> inputBuffer = EntityManager.GetBuffer<EconomyMonthlyProductionInput>(city, true);
                foreach (EconomyMonthlyProductionInput saved in inputBuffer)
                {
                    long key = MakeInputKey(saved.output, saved.input);
                    if (saved.currentMonthKey == currentMonthKey)
                        m_CurrentInputs[key] = saved.currentAmount;
                    else if (saved.currentMonthKey == currentMonthKey - 1)
                    {
                        m_LastMonthKey = saved.currentMonthKey;
                        m_LastInputs[key] = saved.currentAmount;
                    }
                    if (saved.lastMonthKey == currentMonthKey - 1)
                    {
                        m_LastMonthKey = saved.lastMonthKey;
                        m_LastInputs[key] = saved.lastAmount;
                    }
                }
            }
            if (EntityManager.HasBuffer<EconomyMonthlyCatalogSnapshot>(city))
            {
                DynamicBuffer<EconomyMonthlyCatalogSnapshot> catalogBuffer = EntityManager.GetBuffer<EconomyMonthlyCatalogSnapshot>(city, true);
                foreach (EconomyMonthlyCatalogSnapshot saved in catalogBuffer)
                {
                    if (saved.currentMonthKey == currentMonthKey)
                        m_CurrentCatalog[saved.resource] = saved.Current;
                    else if (saved.currentMonthKey == currentMonthKey - 1)
                    {
                        m_LastMonthKey = saved.currentMonthKey;
                        m_LastCatalog[saved.resource] = saved.Current;
                    }
                    if (saved.lastMonthKey == currentMonthKey - 1)
                    {
                        m_LastMonthKey = saved.lastMonthKey;
                        m_LastCatalog[saved.resource] = saved.Last;
                    }
                }
            }
        }

        private void SaveTotals(Entity city)
        {
            if (!EntityManager.HasBuffer<EconomyMonthlyResourceTotals>(city))
                EntityManager.AddBuffer<EconomyMonthlyResourceTotals>(city);
            DynamicBuffer<EconomyMonthlyResourceTotals> buffer = EntityManager.GetBuffer<EconomyMonthlyResourceTotals>(city);
            buffer.Clear();
            var resources = new HashSet<Resource>(m_Current.Keys);
            resources.UnionWith(m_Last.Keys);
            foreach (Resource resource in resources)
            {
                m_Current.TryGetValue(resource, out EconomyMonthlyResourceTotals current);
                m_Last.TryGetValue(resource, out EconomyMonthlyResourceTotals last);
                buffer.Add(new EconomyMonthlyResourceTotals
                {
                    resource = resource,
                    currentMonthKey = m_MonthKey,
                    lastMonthKey = m_LastMonthKey,
                    production = current.production,
                    material = current.material,
                    retail = current.retail,
                    imports = current.imports,
                    exports = current.exports,
                    lastProduction = last.production,
                    lastMaterial = last.material,
                    lastRetail = last.retail,
                    lastImports = last.imports,
                    lastExports = last.exports,
                    priceSumMilli = current.priceSumMilli,
                    markupSumMilli = current.markupSumMilli,
                    buyTradeCostSumMilli = current.buyTradeCostSumMilli,
                    sellTradeCostSumMilli = current.sellTradeCostSumMilli,
                    warehouseSum = current.warehouseSum,
                    industrialStockSum = current.industrialStockSum,
                    retailStockSum = current.retailStockSum,
                    cargoTerminalSum = current.cargoTerminalSum,
                    sampleCount = current.sampleCount,
                    lastPriceSumMilli = last.priceSumMilli,
                    lastMarkupSumMilli = last.markupSumMilli,
                    lastBuyTradeCostSumMilli = last.buyTradeCostSumMilli,
                    lastSellTradeCostSumMilli = last.sellTradeCostSumMilli,
                    lastWarehouseSum = last.warehouseSum,
                    lastIndustrialStockSum = last.industrialStockSum,
                    lastRetailStockSum = last.retailStockSum,
                    lastCargoTerminalSum = last.cargoTerminalSum,
                    lastSampleCount = last.sampleCount
                });
            }
            if (!EntityManager.HasBuffer<EconomyMonthlyProductionInput>(city))
                EntityManager.AddBuffer<EconomyMonthlyProductionInput>(city);
            DynamicBuffer<EconomyMonthlyProductionInput> inputBuffer = EntityManager.GetBuffer<EconomyMonthlyProductionInput>(city);
            inputBuffer.Clear();
            var inputKeys = new HashSet<long>(m_CurrentInputs.Keys);
            inputKeys.UnionWith(m_LastInputs.Keys);
            foreach (long key in inputKeys)
            {
                m_CurrentInputs.TryGetValue(key, out int currentAmount);
                m_LastInputs.TryGetValue(key, out int lastAmount);
                inputBuffer.Add(new EconomyMonthlyProductionInput
                {
                    output = EconomyUtils.GetResource((int)(key >> 32)),
                    input = EconomyUtils.GetResource((int)(uint)key),
                    currentMonthKey = m_MonthKey,
                    lastMonthKey = m_LastMonthKey,
                    currentAmount = currentAmount,
                    lastAmount = lastAmount
                });
            }
            if (!EntityManager.HasBuffer<EconomyMonthlyCatalogSnapshot>(city))
                EntityManager.AddBuffer<EconomyMonthlyCatalogSnapshot>(city);
            DynamicBuffer<EconomyMonthlyCatalogSnapshot> catalogBuffer = EntityManager.GetBuffer<EconomyMonthlyCatalogSnapshot>(city);
            catalogBuffer.Clear();
            var catalogResources = new HashSet<Resource>(m_CurrentCatalog.Keys);
            catalogResources.UnionWith(m_LastCatalog.Keys);
            foreach (Resource resource in catalogResources)
            {
                m_CurrentCatalog.TryGetValue(resource, out EconomyMonthlyCatalogSnapshot current);
                m_LastCatalog.TryGetValue(resource, out EconomyMonthlyCatalogSnapshot last);
                catalogBuffer.Add(new EconomyMonthlyCatalogSnapshot
                {
                    resource = resource,
                    currentMonthKey = m_MonthKey,
                    lastMonthKey = m_LastMonthKey,
                    industrialPriceMilli = current.industrialPriceMilli,
                    retailMarkupMilli = current.retailMarkupMilli,
                    buyTradeCostMilli = current.buyTradeCostMilli,
                    sellTradeCostMilli = current.sellTradeCostMilli,
                    warehouseStock = current.warehouseStock,
                    industrialStock = current.industrialStock,
                    retailStock = current.retailStock,
                    cargoTerminalStock = current.cargoTerminalStock,
                    lastIndustrialPriceMilli = last.industrialPriceMilli,
                    lastRetailMarkupMilli = last.retailMarkupMilli,
                    lastBuyTradeCostMilli = last.buyTradeCostMilli,
                    lastSellTradeCostMilli = last.sellTradeCostMilli,
                    lastWarehouseStock = last.warehouseStock,
                    lastIndustrialStock = last.industrialStock,
                    lastRetailStock = last.retailStock,
                    lastCargoTerminalStock = last.cargoTerminalStock
                });
            }
        }

        private void Add(Resource resource, int production = 0, int material = 0, int retail = 0, int imports = 0, int exports = 0)
        {
            if (resource == Resource.NoResource)
                return;
            m_Current.TryGetValue(resource, out EconomyMonthlyResourceTotals value);
            value.production += production;
            value.material += material;
            value.retail += retail;
            value.imports += imports;
            value.exports += exports;
            m_Current[resource] = value;
        }

        private void AddCatalogSample(Resource resource, float industrialPrice, float markup, float buyCost, float sellCost, int warehouse, int industrial, int retail, int cargo)
        {
            m_CurrentCatalog[resource] = new EconomyMonthlyCatalogSnapshot
            {
                resource = resource,
                industrialPriceMilli = (long)Math.Round(industrialPrice * 1000d),
                retailMarkupMilli = (long)Math.Round(markup * 1000d),
                buyTradeCostMilli = (long)Math.Round(buyCost * 1000d),
                sellTradeCostMilli = (long)Math.Round(sellCost * 1000d),
                warehouseStock = warehouse,
                industrialStock = industrial,
                retailStock = retail,
                cargoTerminalStock = cargo
            };
        }

        private Dictionary<Resource, float> GetAverageTradeCosts(bool useSellCost)
        {
            var totals = new Dictionary<Resource, float>();
            var counts = new Dictionary<Resource, int>();
            using (NativeArray<Entity> entities = m_TradeCostQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity entity in entities)
                {
                    DynamicBuffer<Game.Companies.TradeCost> costs = EntityManager.GetBuffer<Game.Companies.TradeCost>(entity, true);
                    foreach (Game.Companies.TradeCost cost in costs)
                    {
                        float value = useSellCost ? cost.m_SellCost : cost.m_BuyCost;
                        if (value < 0 || cost.m_Resource == Resource.NoResource)
                            continue;
                        totals.TryGetValue(cost.m_Resource, out float total);
                        counts.TryGetValue(cost.m_Resource, out int count);
                        totals[cost.m_Resource] = total + value;
                        counts[cost.m_Resource] = count + 1;
                    }
                }
            }
            foreach (Resource resource in new List<Resource>(totals.Keys))
                totals[resource] /= counts[resource];
            return totals;
        }

        private void AccumulateStoredResources(EntityQuery query, Dictionary<Resource, int> totals)
        {
            using (NativeArray<Entity> entities = query.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity entity in entities)
                {
                    DynamicBuffer<Game.Economy.Resources> resources = EntityManager.GetBuffer<Game.Economy.Resources>(entity, true);
                    foreach (Game.Economy.Resources entry in resources)
                    {
                        if (entry.m_Resource == Resource.Money || entry.m_Amount <= 0)
                            continue;
                        totals.TryGetValue(entry.m_Resource, out int amount);
                        totals[entry.m_Resource] = amount + entry.m_Amount;
                    }
                }
            }
        }

        private void AddInput(Resource output, Resource input, int amount)
        {
            if (output == Resource.NoResource || input == Resource.NoResource || amount <= 0)
                return;
            long key = MakeInputKey(output, input);
            if (key < 0)
                return;
            m_CurrentInputs.TryGetValue(key, out int current);
            m_CurrentInputs[key] = current + amount;
        }

        private static long MakeInputKey(Resource output, Resource input)
        {
            int outputIndex = EconomyUtils.GetResourceIndex(output);
            int inputIndex = EconomyUtils.GetResourceIndex(input);
            return outputIndex < 0 || inputIndex < 0 ? -1 : ((long)(uint)outputIndex << 32) | (uint)inputIndex;
        }

        public bool TryGetTotals(Resource resource, bool lastMonth, out EconomyMonthlyResourceTotals totals)
        {
            return (lastMonth ? m_Last : m_Current).TryGetValue(resource, out totals);
        }

        public bool TryGetInputTotal(Resource output, Resource input, bool lastMonth, out int amount)
        {
            return (lastMonth ? m_LastInputs : m_CurrentInputs).TryGetValue(MakeInputKey(output, input), out amount);
        }

        public bool TryGetCatalogSnapshot(Resource resource, bool lastMonth, out EconomyMonthlyCatalogSnapshot snapshot)
        {
            return (lastMonth ? m_LastCatalog : m_CurrentCatalog).TryGetValue(resource, out snapshot);
        }
    }

    public struct EconomyMonthlyProductionInput : IBufferElementData, ISerializable
    {
        public Resource output;
        public Resource input;
        public int currentMonthKey;
        public int lastMonthKey;
        public int currentAmount;
        public int lastAmount;

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(EconomyUtils.GetResourceIndex(output)); writer.Write(EconomyUtils.GetResourceIndex(input));
            writer.Write(currentMonthKey); writer.Write(lastMonthKey);
            writer.Write(currentAmount); writer.Write(lastAmount);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.Read(out int outputIndex); output = EconomyUtils.GetResource(outputIndex);
            reader.Read(out int inputIndex); input = EconomyUtils.GetResource(inputIndex);
            reader.Read(out currentMonthKey); reader.Read(out lastMonthKey);
            reader.Read(out currentAmount); reader.Read(out lastAmount);
        }
    }

    public struct EconomyMonthlyCatalogSnapshot : IBufferElementData, ISerializable
    {
        public Resource resource;
        public int currentMonthKey;
        public int lastMonthKey;
        public long industrialPriceMilli;
        public long retailMarkupMilli;
        public long buyTradeCostMilli;
        public long sellTradeCostMilli;
        public int warehouseStock;
        public int industrialStock;
        public int retailStock;
        public int cargoTerminalStock;
        public long lastIndustrialPriceMilli;
        public long lastRetailMarkupMilli;
        public long lastBuyTradeCostMilli;
        public long lastSellTradeCostMilli;
        public int lastWarehouseStock;
        public int lastIndustrialStock;
        public int lastRetailStock;
        public int lastCargoTerminalStock;

        public EconomyMonthlyCatalogSnapshot Current => new EconomyMonthlyCatalogSnapshot
        {
            resource = resource,
            industrialPriceMilli = industrialPriceMilli,
            retailMarkupMilli = retailMarkupMilli,
            buyTradeCostMilli = buyTradeCostMilli,
            sellTradeCostMilli = sellTradeCostMilli,
            warehouseStock = warehouseStock,
            industrialStock = industrialStock,
            retailStock = retailStock,
            cargoTerminalStock = cargoTerminalStock
        };

        public EconomyMonthlyCatalogSnapshot Last => new EconomyMonthlyCatalogSnapshot
        {
            resource = resource,
            industrialPriceMilli = lastIndustrialPriceMilli,
            retailMarkupMilli = lastRetailMarkupMilli,
            buyTradeCostMilli = lastBuyTradeCostMilli,
            sellTradeCostMilli = lastSellTradeCostMilli,
            warehouseStock = lastWarehouseStock,
            industrialStock = lastIndustrialStock,
            retailStock = lastRetailStock,
            cargoTerminalStock = lastCargoTerminalStock
        };

        public float IndustrialPrice => (float)(industrialPriceMilli / 1000d);
        public float RetailMarkup => (float)(retailMarkupMilli / 1000d);
        public float BuyTradeCost => (float)(buyTradeCostMilli / 1000d);
        public float SellTradeCost => (float)(sellTradeCostMilli / 1000d);

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(EconomyUtils.GetResourceIndex(resource));
            writer.Write(currentMonthKey); writer.Write(lastMonthKey);
            writer.Write(industrialPriceMilli); writer.Write(retailMarkupMilli); writer.Write(buyTradeCostMilli); writer.Write(sellTradeCostMilli);
            writer.Write(warehouseStock); writer.Write(industrialStock); writer.Write(retailStock); writer.Write(cargoTerminalStock);
            writer.Write(lastIndustrialPriceMilli); writer.Write(lastRetailMarkupMilli); writer.Write(lastBuyTradeCostMilli); writer.Write(lastSellTradeCostMilli);
            writer.Write(lastWarehouseStock); writer.Write(lastIndustrialStock); writer.Write(lastRetailStock); writer.Write(lastCargoTerminalStock);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.Read(out int resourceIndex); resource = EconomyUtils.GetResource(resourceIndex);
            reader.Read(out currentMonthKey); reader.Read(out lastMonthKey);
            reader.Read(out industrialPriceMilli); reader.Read(out retailMarkupMilli); reader.Read(out buyTradeCostMilli); reader.Read(out sellTradeCostMilli);
            reader.Read(out warehouseStock); reader.Read(out industrialStock); reader.Read(out retailStock); reader.Read(out cargoTerminalStock);
            reader.Read(out lastIndustrialPriceMilli); reader.Read(out lastRetailMarkupMilli); reader.Read(out lastBuyTradeCostMilli); reader.Read(out lastSellTradeCostMilli);
            reader.Read(out lastWarehouseStock); reader.Read(out lastIndustrialStock); reader.Read(out lastRetailStock); reader.Read(out lastCargoTerminalStock);
        }
    }

    public struct EconomyMonthlyResourceTotals : IBufferElementData, ISerializable
    {
        public Resource resource;
        public int currentMonthKey;
        public int lastMonthKey;
        public int production;
        public int material;
        public int retail;
        public int imports;
        public int exports;
        public int lastProduction;
        public int lastMaterial;
        public int lastRetail;
        public int lastImports;
        public int lastExports;
        public long priceSumMilli;
        public long markupSumMilli;
        public long buyTradeCostSumMilli;
        public long sellTradeCostSumMilli;
        public long warehouseSum;
        public long industrialStockSum;
        public long retailStockSum;
        public long cargoTerminalSum;
        public int sampleCount;
        public long lastPriceSumMilli;
        public long lastMarkupSumMilli;
        public long lastBuyTradeCostSumMilli;
        public long lastSellTradeCostSumMilli;
        public long lastWarehouseSum;
        public long lastIndustrialStockSum;
        public long lastRetailStockSum;
        public long lastCargoTerminalSum;
        public int lastSampleCount;

        public EconomyMonthlyResourceTotals Current => new EconomyMonthlyResourceTotals { production = production, material = material, retail = retail, imports = imports, exports = exports, priceSumMilli = priceSumMilli, markupSumMilli = markupSumMilli, buyTradeCostSumMilli = buyTradeCostSumMilli, sellTradeCostSumMilli = sellTradeCostSumMilli, warehouseSum = warehouseSum, industrialStockSum = industrialStockSum, retailStockSum = retailStockSum, cargoTerminalSum = cargoTerminalSum, sampleCount = sampleCount };
        public EconomyMonthlyResourceTotals Last => new EconomyMonthlyResourceTotals { production = lastProduction, material = lastMaterial, retail = lastRetail, imports = lastImports, exports = lastExports, priceSumMilli = lastPriceSumMilli, markupSumMilli = lastMarkupSumMilli, buyTradeCostSumMilli = lastBuyTradeCostSumMilli, sellTradeCostSumMilli = lastSellTradeCostSumMilli, warehouseSum = lastWarehouseSum, industrialStockSum = lastIndustrialStockSum, retailStockSum = lastRetailStockSum, cargoTerminalSum = lastCargoTerminalSum, sampleCount = lastSampleCount };
        public float AverageIndustrialPrice => sampleCount > 0 ? (float)(priceSumMilli / (double)sampleCount / 1000d) : 0f;
        public float AverageMarkup => sampleCount > 0 ? (float)(markupSumMilli / (double)sampleCount / 1000d) : 0f;
        public float AverageBuyTradeCost => sampleCount > 0 ? (float)(buyTradeCostSumMilli / (double)sampleCount / 1000d) : 0f;
        public float AverageSellTradeCost => sampleCount > 0 ? (float)(sellTradeCostSumMilli / (double)sampleCount / 1000d) : 0f;
        public int AverageWarehouseStock => sampleCount > 0 ? (int)Math.Round(warehouseSum / (double)sampleCount) : 0;
        public int AverageIndustrialStock => sampleCount > 0 ? (int)Math.Round(industrialStockSum / (double)sampleCount) : 0;
        public int AverageRetailStock => sampleCount > 0 ? (int)Math.Round(retailStockSum / (double)sampleCount) : 0;
        public int AverageCargoStock => sampleCount > 0 ? (int)Math.Round(cargoTerminalSum / (double)sampleCount) : 0;

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(EconomyUtils.GetResourceIndex(resource));
            writer.Write(currentMonthKey); writer.Write(lastMonthKey);
            writer.Write(production); writer.Write(material); writer.Write(retail); writer.Write(imports); writer.Write(exports);
            writer.Write(lastProduction); writer.Write(lastMaterial); writer.Write(lastRetail); writer.Write(lastImports); writer.Write(lastExports);
            writer.Write(priceSumMilli); writer.Write(markupSumMilli); writer.Write(warehouseSum); writer.Write(industrialStockSum); writer.Write(retailStockSum); writer.Write(cargoTerminalSum); writer.Write(sampleCount);
            writer.Write(buyTradeCostSumMilli); writer.Write(sellTradeCostSumMilli);
            writer.Write(lastPriceSumMilli); writer.Write(lastMarkupSumMilli); writer.Write(lastWarehouseSum); writer.Write(lastIndustrialStockSum); writer.Write(lastRetailStockSum); writer.Write(lastCargoTerminalSum); writer.Write(lastSampleCount);
            writer.Write(lastBuyTradeCostSumMilli); writer.Write(lastSellTradeCostSumMilli);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.Read(out int resourceIndex); resource = EconomyUtils.GetResource(resourceIndex);
            reader.Read(out currentMonthKey); reader.Read(out lastMonthKey);
            reader.Read(out production); reader.Read(out material); reader.Read(out retail); reader.Read(out imports); reader.Read(out exports);
            reader.Read(out lastProduction); reader.Read(out lastMaterial); reader.Read(out lastRetail); reader.Read(out lastImports); reader.Read(out lastExports);
            reader.Read(out priceSumMilli); reader.Read(out markupSumMilli); reader.Read(out warehouseSum); reader.Read(out industrialStockSum); reader.Read(out retailStockSum); reader.Read(out cargoTerminalSum); reader.Read(out sampleCount);
            reader.Read(out buyTradeCostSumMilli); reader.Read(out sellTradeCostSumMilli);
            reader.Read(out lastPriceSumMilli); reader.Read(out lastMarkupSumMilli); reader.Read(out lastWarehouseSum); reader.Read(out lastIndustrialStockSum); reader.Read(out lastRetailStockSum); reader.Read(out lastCargoTerminalSum); reader.Read(out lastSampleCount);
            reader.Read(out lastBuyTradeCostSumMilli); reader.Read(out lastSellTradeCostSumMilli);
        }
    }
}
