using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Colossal.UI.Binding;
using Game.Buildings;
using Game.City;
using Game.Common;
using Game;
using Game.Companies;
using Game.Economy;
using Game.Prefabs;
using Game.SceneFlow;
using Game.Simulation;
using Game.UI;
using Game.Tools;
using Game.UI.InGame;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace EconomyMakesSense
{
    public sealed partial class EconomyMakesSenseUISystem : UISystemBase
    {
        private ValueBinding<bool> m_DialogOpen;
        private ValueBinding<string> m_ActiveTab;
        private ValueBinding<string> m_ResourceFilter;
        private ValueBinding<string> m_PricesRows;
        private ValueBinding<string> m_ThisMonthPricesRows;
        private ValueBinding<string> m_LastMonthPricesRows;
        private ValueBinding<string> m_ProductionRows;
        private ValueBinding<string> m_ThisMonthProductionRows;
        private ValueBinding<string> m_LastMonthProductionRows;
        private ValueBinding<string> m_TradeRows;
        private ValueBinding<string> m_ThisMonthTradeRows;
        private ValueBinding<string> m_LastTradeRows;
        private ValueBinding<bool> m_Realtime;
        private ValueBinding<string> m_TradePeriod;
        private ValueBinding<string> m_TradeMonthLabel;
        private EntityQuery m_ProcessQuery;
        private EntityQuery m_ResourceCategoryQuery;
        private EntityQuery m_TradeCostQuery;
        private EntityQuery m_ExtractorCompanyQuery;
        private EntityQuery m_ProcessingCompanyQuery;
        private EntityQuery m_IndustrialStockQuery;
        private EntityQuery m_WarehouseStockQuery;
        private EntityQuery m_RetailStockQuery;
        private EntityQuery m_CargoTerminalStockQuery;
        private float m_NextRealtimeRefresh;
        private bool m_HasPublishedCatalog;
        private bool m_PauseRefreshIssuedForOpen;
        private bool m_RestorePauseAfterRefresh;
        private float m_RestorePauseAt;
        private float m_OpenPauseCheckUntil;
        private readonly Dictionary<string, string> m_LastCatalogDiagnostics = new Dictionary<string, string>();
        private string m_LastUiDiagnostic;
        private int m_LastObservedCalendarMonthKey = -1;
        private string m_LastTradeMonthLabel;
        private ValueBinding<int> m_PricesDialogX;
        private ValueBinding<int> m_PricesDialogY;
        private ValueBinding<int> m_PricesDialogWidth;
        private ValueBinding<int> m_PricesDialogHeight;
        private ValueBinding<int> m_ProductionDialogX;
        private ValueBinding<int> m_ProductionDialogY;
        private ValueBinding<int> m_ProductionDialogWidth;
        private ValueBinding<int> m_ProductionDialogHeight;
        private ValueBinding<int> m_StorageDialogX;
        private ValueBinding<int> m_StorageDialogY;
        private ValueBinding<int> m_StorageDialogWidth;
        private ValueBinding<int> m_StorageDialogHeight;
        private ValueBinding<int> m_TradeDialogX;
        private ValueBinding<int> m_TradeDialogY;
        private ValueBinding<int> m_TradeDialogWidth;
        private ValueBinding<int> m_TradeDialogHeight;
        private ValueBinding<int> m_DialogFontSize;
        private int m_LastDialogFontSize = -1;

        protected override void OnCreate()
        {
            base.OnCreate();
            EconomyMakesSenseSettings settings = Mod.Settings;
            MigrateLegacyDialogGeometry(settings);
            m_ProcessQuery = GetEntityQuery(ComponentType.ReadOnly<PrefabData>(), ComponentType.ReadOnly<IndustrialProcessData>());
            m_ResourceCategoryQuery = GetEntityQuery(
                ComponentType.ReadOnly<PrefabData>(),
                ComponentType.ReadOnly<UIGroupElement>(),
                ComponentType.ReadOnly<UIResourceCategoryData>(),
                ComponentType.ReadOnly<UIObjectData>());
            m_TradeCostQuery = GetEntityQuery(ComponentType.ReadOnly<TradeCost>());
            m_ExtractorCompanyQuery = GetEntityQuery(
                ComponentType.ReadOnly<Game.Companies.ExtractorCompany>(),
                ComponentType.ReadOnly<CompanyStatisticData>(),
                ComponentType.ReadOnly<PropertyRenter>(),
                ComponentType.ReadOnly<Game.Economy.Resources>(),
                ComponentType.ReadOnly<PrefabRef>(),
                ComponentType.ReadOnly<WorkProvider>(),
                ComponentType.ReadOnly<UpdateFrame>(),
                ComponentType.ReadOnly<CompanyData>(),
                ComponentType.ReadOnly<Employee>(),
                ComponentType.Exclude<Deleted>(),
                ComponentType.Exclude<Temp>());
            m_ProcessingCompanyQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<IndustrialCompany>(),
                    ComponentType.ReadOnly<PrefabRef>(),
                    ComponentType.ReadOnly<WorkProvider>(),
                    ComponentType.ReadOnly<Employee>(),
                    ComponentType.ReadOnly<PropertyRenter>(),
                    ComponentType.ReadOnly<UpdateFrame>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Game.Companies.ExtractorCompany>(),
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });
            m_IndustrialStockQuery = GetEntityQuery(ComponentType.ReadOnly<IndustrialCompany>(), ComponentType.ReadOnly<Game.Economy.Resources>(), ComponentType.Exclude<Game.Companies.StorageCompany>(), ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Temp>());
            m_WarehouseStockQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Game.Companies.StorageCompany>(), ComponentType.ReadOnly<Game.Economy.Resources>() },
                None = new[] { ComponentType.ReadOnly<Game.Objects.OutsideConnection>(), ComponentType.ReadOnly<Game.Buildings.CargoTransportStation>(), ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Temp>() }
            });
            m_RetailStockQuery = GetEntityQuery(ComponentType.ReadOnly<CommercialCompany>(), ComponentType.ReadOnly<Game.Economy.Resources>(), ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Temp>());
            m_CargoTerminalStockQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Game.Buildings.CargoTransportStation>(), ComponentType.ReadOnly<Game.Economy.Resources>() },
                None = new[] { ComponentType.ReadOnly<Game.Objects.OutsideConnection>(), ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Temp>() }
            });

            AddBinding(m_DialogOpen = new ValueBinding<bool>("economymakessense", "dialogOpen", settings?.DialogOpen ?? false));
            AddBinding(m_ActiveTab = new ValueBinding<string>("economymakessense", "activeTab", settings?.ActiveTab ?? "prices"));
            AddBinding(m_ResourceFilter = new ValueBinding<string>("economymakessense", "resourceFilter", settings?.ResourceFilter ?? "all"));
            AddBinding(m_PricesRows = new ValueBinding<string>("economymakessense", "pricesRows", "[]"));
            AddBinding(m_ThisMonthPricesRows = new ValueBinding<string>("economymakessense", "thisMonthPricesRows", "[]"));
            AddBinding(m_LastMonthPricesRows = new ValueBinding<string>("economymakessense", "lastMonthPricesRows", "[]"));
            AddBinding(m_ProductionRows = new ValueBinding<string>("economymakessense", "productionRows", "[]"));
            AddBinding(m_ThisMonthProductionRows = new ValueBinding<string>("economymakessense", "thisMonthProductionRows", "[]"));
            AddBinding(m_LastMonthProductionRows = new ValueBinding<string>("economymakessense", "lastMonthProductionRows", "[]"));
            AddBinding(m_TradeRows = new ValueBinding<string>("economymakessense", "tradeRows", "[]"));
            AddBinding(m_ThisMonthTradeRows = new ValueBinding<string>("economymakessense", "thisMonthTradeRows", "[]"));
            AddBinding(m_LastTradeRows = new ValueBinding<string>("economymakessense", "lastTradeRows", "[]"));
            AddBinding(m_Realtime = new ValueBinding<bool>("economymakessense", "realtime", settings?.Realtime ?? false));
            string initialPeriod = settings?.TradePeriod;
            if (initialPeriod != "average" && initialPeriod != "this" && initialPeriod != "last") initialPeriod = "average";
            AddBinding(m_TradePeriod = new ValueBinding<string>("economymakessense", "tradePeriod", initialPeriod));
            AddBinding(m_TradeMonthLabel = new ValueBinding<string>("economymakessense", "tradeMonthLabel", "Average"));
            m_LastTradeMonthLabel = "Average";
            AddBinding(m_PricesDialogX = new ValueBinding<int>("economymakessense", "pricesDialogX", settings?.PricesDialogX ?? -1));
            AddBinding(m_PricesDialogY = new ValueBinding<int>("economymakessense", "pricesDialogY", settings?.PricesDialogY ?? -1));
            AddBinding(m_PricesDialogWidth = new ValueBinding<int>("economymakessense", "pricesDialogWidth", settings?.PricesDialogWidth ?? -1));
            AddBinding(m_PricesDialogHeight = new ValueBinding<int>("economymakessense", "pricesDialogHeight", settings?.PricesDialogHeight ?? -1));
            AddBinding(m_ProductionDialogX = new ValueBinding<int>("economymakessense", "productionDialogX", settings?.ProductionDialogX ?? -1));
            AddBinding(m_ProductionDialogY = new ValueBinding<int>("economymakessense", "productionDialogY", settings?.ProductionDialogY ?? -1));
            AddBinding(m_ProductionDialogWidth = new ValueBinding<int>("economymakessense", "productionDialogWidth", settings?.ProductionDialogWidth ?? -1));
            AddBinding(m_ProductionDialogHeight = new ValueBinding<int>("economymakessense", "productionDialogHeight", settings?.ProductionDialogHeight ?? -1));
            AddBinding(m_StorageDialogX = new ValueBinding<int>("economymakessense", "storageDialogX", settings?.StorageDialogX ?? -1));
            AddBinding(m_StorageDialogY = new ValueBinding<int>("economymakessense", "storageDialogY", settings?.StorageDialogY ?? -1));
            AddBinding(m_StorageDialogWidth = new ValueBinding<int>("economymakessense", "storageDialogWidth", settings?.StorageDialogWidth ?? -1));
            AddBinding(m_StorageDialogHeight = new ValueBinding<int>("economymakessense", "storageDialogHeight", settings?.StorageDialogHeight ?? -1));
            AddBinding(m_TradeDialogX = new ValueBinding<int>("economymakessense", "tradeDialogX", settings?.TradeDialogX ?? -1));
            AddBinding(m_TradeDialogY = new ValueBinding<int>("economymakessense", "tradeDialogY", settings?.TradeDialogY ?? -1));
            AddBinding(m_TradeDialogWidth = new ValueBinding<int>("economymakessense", "tradeDialogWidth", settings?.TradeDialogWidth ?? -1));
            AddBinding(m_TradeDialogHeight = new ValueBinding<int>("economymakessense", "tradeDialogHeight", settings?.TradeDialogHeight ?? -1));
            AddBinding(m_DialogFontSize = new ValueBinding<int>("economymakessense", "dialogFontSize", settings?.DialogFontSize ?? 100));

            AddBinding(new TriggerBinding("economymakessense", "toggleDialog", ToggleDialog));
            AddBinding(new TriggerBinding("economymakessense", "closeDialog", () => SetDialogOpen(false)));
            AddBinding(new TriggerBinding<string>("economymakessense", "setActiveTab", SetActiveTab));
            AddBinding(new TriggerBinding<string>("economymakessense", "setResourceFilter", SetResourceFilter));
            AddBinding(new TriggerBinding<string>("economymakessense", "setDialogPosition", SetDialogPosition));
            AddBinding(new TriggerBinding<string>("economymakessense", "setDialogSize", SetDialogSize));
            AddBinding(new TriggerBinding<string>("economymakessense", "uiDiagnostic", ReportUiDiagnostic));
            AddBinding(new TriggerBinding("economymakessense", "refreshData", RefreshFromUi));
            AddBinding(new TriggerBinding<bool>("economymakessense", "setRealtime", SetRealtime));
            AddBinding(new TriggerBinding<string>("economymakessense", "setTradePeriod", SetTradePeriod));
            Mod.Log.Info($"UI bindings registered: pricesRows={m_PricesRows.value?.Length ?? 0} chars, productionRows={m_ProductionRows.value?.Length ?? 0} chars.");
        }

        protected override void OnUpdate()
        {
            base.OnUpdate();
            UpdatePauseRefresh();
            TimeSystem timeSystem = World.GetExistingSystemManaged<TimeSystem>();
            if (timeSystem != null)
            {
                DateTime date = timeSystem.GetCurrentDateTime();
                int monthKey = date.Year * 12 + date.Month;
                if (m_DialogOpen.value)
                    UpdateTradeMonthLabel(date, Mod.Settings?.TradePeriod);
                if (m_LastObservedCalendarMonthKey < 0)
                    m_LastObservedCalendarMonthKey = monthKey;
                else if (monthKey != m_LastObservedCalendarMonthKey)
                {
                    m_LastObservedCalendarMonthKey = monthKey;
                    m_NextRealtimeRefresh = UnityEngine.Time.realtimeSinceStartup + 3f;
                    RefreshCatalog(collectWhenClosed: true, monthTransition: true);
                    return;
                }
            }
            int fontSize = Math.Max(80, Math.Min(Mod.Settings?.DialogFontSize ?? 100, 200));
            if (fontSize != m_LastDialogFontSize)
            {
                m_LastDialogFontSize = fontSize;
                m_DialogFontSize.Update(fontSize);
            }

            if (m_DialogOpen.value && !m_HasPublishedCatalog && UnityEngine.Time.realtimeSinceStartup >= m_NextRealtimeRefresh)
            {
                RefreshCatalog();
                return;
            }

            if (!m_DialogOpen.value || !m_Realtime.value || UnityEngine.Time.realtimeSinceStartup < m_NextRealtimeRefresh)
                return;

            m_NextRealtimeRefresh = UnityEngine.Time.realtimeSinceStartup + 3f;
            RefreshCatalog();
        }

        private void RefreshCatalog(bool detailedDiagnostics = false, bool collectWhenClosed = false, bool monthTransition = false)
        {
            if (!m_DialogOpen.value && !collectWhenClosed)
            {
                LogCatalogDiagnostic("refresh", "Skipped data collection because dialog is closed.");
                return;
            }

            m_NextRealtimeRefresh = UnityEngine.Time.realtimeSinceStartup + 3f;
            try
            {
                LogCatalogDiagnostic("refresh", "Catalog refresh started.", detailedDiagnostics);
                TimeSystem timeSystem = World.GetExistingSystemManaged<TimeSystem>();
                DateTime date = timeSystem != null ? timeSystem.GetCurrentDateTime() : DateTime.MinValue;
                ResourceSystem resourceSystem = World.GetExistingSystemManaged<ResourceSystem>();
                PrefabSystem prefabSystem = World.GetExistingSystemManaged<PrefabSystem>();
                LogCatalogDiagnostic("systems", $"ResourceSystem={resourceSystem != null}, PrefabSystem={prefabSystem != null}.", detailedDiagnostics);
                if (resourceSystem == null || prefabSystem == null)
                {
                    LogCatalogDiagnostic("systems", "Catalog systems are not ready yet.", detailedDiagnostics);
                    return;
                }

                ResourcePrefabs resourcePrefabs = resourceSystem.GetPrefabs();
                var resourceRows = new Dictionary<Resource, EconomyResourceAmount>();
                var resourceData = new Dictionary<Resource, ResourceData>();
                var consumers = new Dictionary<Resource, bool>();
                Dictionary<Resource, float> tradeCosts;
                Dictionary<Resource, float> sellTradeCosts;
                try
                {
                    tradeCosts = GetAverageTradeCosts();
                    sellTradeCosts = GetAverageTradeCosts(useSellCost: true);
                }
                catch (Exception exception)
                {
                    tradeCosts = new Dictionary<Resource, float>();
                    sellTradeCosts = new Dictionary<Resource, float>();
                    LogCatalogDiagnostic("trade-costs", "Lookup failed: " + exception, true);
                }
                var prices = new List<EconomyPriceRow>();
                int enumResourceCount = 0;
                int missingResourcePrefabCount = 0;
                int missingIconCount = 0;

                foreach (Resource resource in Enum.GetValues(typeof(Resource)))
                {
                if (resource == Resource.NoResource || resource == Resource.All || resource == Resource.Last)
                    continue;
                enumResourceCount++;

                Entity entity = resourcePrefabs[resource];
                if (entity == Entity.Null || !EntityManager.Exists(entity) || !EntityManager.HasComponent<ResourceData>(entity))
                {
                    missingResourcePrefabCount++;
                    continue;
                }

                ResourceData data = EntityManager.GetComponentData<ResourceData>(entity);
                ResourcePrefab prefab = prefabSystem.GetPrefab<ResourcePrefab>(entity);
                string icon = ImageSystem.GetIcon(prefab);
                if (string.IsNullOrWhiteSpace(icon))
                {
                    missingIconCount++;
                    continue;
                }
                string name = resource.ToString();
                bool consumer = data.m_IsLeisure || data.m_BaseConsumption > 0 || data.m_CarConsumption > 0 ||
                    data.m_ChildWeight > 0 || data.m_TeenWeight > 0 || data.m_AdultWeight > 0 || data.m_ElderlyWeight > 0;
                resourceData[resource] = data;
                consumers[resource] = consumer;
                resourceRows[resource] = new EconomyResourceAmount { name = name, icon = icon, amount = 0 };
                prices.Add(new EconomyPriceRow
                {
                    resource = name,
                    name = name,
                    icon = icon,
                    consumer = consumer,
                    currentPrice = EconomyUtils.GetMarketPrice(data),
                    initialPrice = data.m_Price.x,
                    markup = data.m_Price.y,
                    tradeCost = tradeCosts.TryGetValue(resource, out float tradeCost) ? tradeCost : -1
                });
                }

                Dictionary<Resource, string> resourceCategories = GetResourceCategories(prefabSystem, resourceData);
                var recipesByOutput = new Dictionary<Resource, List<EconomyRecipe>>();
                var intermediateResources = new HashSet<Resource>();
                int processPrefabCount = 0;
                int processSkippedUnknownOutputCount = 0;
                int processSkippedNoInputCount = 0;
                int processSkippedSameResourceCount = 0;
                using (NativeArray<Entity> processes = m_ProcessQuery.ToEntityArray(Allocator.Temp))
                {
                    processPrefabCount = processes.Length;
                    foreach (Entity processEntity in processes)
                    {
                        IndustrialProcessData process = EntityManager.GetComponentData<IndustrialProcessData>(processEntity);
                        if (!resourceRows.ContainsKey(process.m_Output.m_Resource))
                        {
                            processSkippedUnknownOutputCount++;
                            continue;
                        }

                        if (process.m_Output.m_Resource == process.m_Input1.m_Resource ||
                            process.m_Output.m_Resource == process.m_Input2.m_Resource)
                        {
                            processSkippedSameResourceCount++;
                            continue;
                        }

                        string outputCategory = resourceCategories.TryGetValue(process.m_Output.m_Resource, out string mappedOutputCategory)
                            ? mappedOutputCategory
                            : GetFallbackResourceCategory(resourceData[process.m_Output.m_Resource]);
                        // Intermediate resources feed production of material goods; immaterial outputs do not count here.
                        if (outputCategory != "Immaterial Goods")
                        {
                            if (process.m_Input1.m_Resource != Resource.NoResource && process.m_Input1.m_Resource != process.m_Output.m_Resource)
                                intermediateResources.Add(process.m_Input1.m_Resource);
                            if (process.m_Input2.m_Resource != Resource.NoResource && process.m_Input2.m_Resource != process.m_Output.m_Resource)
                                intermediateResources.Add(process.m_Input2.m_Resource);
                        }

                        var inputs = new List<EconomyResourceAmount>();
                        AddRecipeInput(inputs, process.m_Input1, resourceRows);
                        AddRecipeInput(inputs, process.m_Input2, resourceRows);
                        if (inputs.Count == 0 && !EconomyUtils.IsExtractorResource(process.m_Output.m_Resource))
                        {
                            processSkippedNoInputCount++;
                            continue;
                        }

                        if (!recipesByOutput.TryGetValue(process.m_Output.m_Resource, out List<EconomyRecipe> recipes))
                            recipesByOutput[process.m_Output.m_Resource] = recipes = new List<EconomyRecipe>();
                        ResourceData outputData = resourceData[process.m_Output.m_Resource];
                        int workPerUnit = EntityManager.HasComponent<CommercialCompanyData>(processEntity)
                            ? outputData.m_NeededWorkPerUnit.y
                            : outputData.m_NeededWorkPerUnit.x;
                        float workforce = EconomyUtils.GetWorkerWorkforce(50, 0) * EconomyUtils.kCompanyUpdatesPerDay;
                        int perMonthPerStandardWorker = workPerUnit > 0
                            ? (int)Math.Ceiling(process.m_Output.m_Amount * workforce / workPerUnit)
                            : 0;
                        recipes.Add(new EconomyRecipe
                        {
                            inputs = inputs.ToArray(),
                            output = process.m_Output.m_Amount,
                            productionPerMonthPerWorker = perMonthPerStandardWorker
                        });
                    }
                }
                foreach (Resource resource in new List<Resource>(resourceCategories.Keys))
                {
                    if (resourceCategories[resource] == "Processed Goods")
                        resourceCategories[resource] = intermediateResources.Contains(resource) ? "Intermediate Goods" : "Final Goods";
                }

                foreach (EconomyPriceRow priceRow in prices)
                {
                    Resource resource = (Resource)Enum.Parse(typeof(Resource), priceRow.resource);
                    string category = resourceCategories.TryGetValue(resource, out string mappedCategory)
                        ? mappedCategory
                        : GetFallbackResourceCategory(resourceData[resource]);
                    priceRow.category = category;
                    priceRow.categoryOrder = GetResourceCategoryOrder(category);
                }
                LogCatalogDiagnostic("resources", $"Enum resources={enumResourceCount}, rows with icons={prices.Count}, missing prefabs/data={missingResourcePrefabCount}, skipped missing icons={missingIconCount}.", detailedDiagnostics);
                if (m_DialogOpen.value)
                {
                    string pricesJson = SerializePriceRows(prices);
                    LogCatalogDiagnostic("prices", $"Serialized {prices.Count} rows into {pricesJson.Length} chars; JSON starts '{pricesJson.Substring(0, Math.Min(80, pricesJson.Length))}'; publishing pricesRows.", detailedDiagnostics);
                    m_PricesRows.Update(pricesJson);
                    m_ThisMonthPricesRows.Update(SerializePriceRows(GetMonthlyPriceRows(prices, false)));
                    m_LastMonthPricesRows.Update(SerializePriceRows(GetMonthlyPriceRows(prices, true)));
                }

                int rawRecipeGroupsReduced = 0;
                foreach (KeyValuePair<Resource, List<EconomyRecipe>> pair in new List<KeyValuePair<Resource, List<EconomyRecipe>>>(recipesByOutput))
                {
                    string category = resourceCategories.TryGetValue(pair.Key, out string mappedCategory)
                        ? mappedCategory
                        : GetFallbackResourceCategory(resourceData[pair.Key]);
                    if (category != "Raw Resources" || pair.Value.Count < 2)
                        continue;

                    EconomyRecipe displayedRecipe = pair.Value[0];
                    foreach (EconomyRecipe recipe in pair.Value)
                    {
                        if (recipe.output < displayedRecipe.output)
                            displayedRecipe = recipe;
                    }
                    recipesByOutput[pair.Key] = new List<EconomyRecipe> { displayedRecipe };
                    rawRecipeGroupsReduced++;
                }
                int recipesAccepted = 0;
                foreach (List<EconomyRecipe> recipes in recipesByOutput.Values)
                    recipesAccepted += recipes.Count;
                LogCatalogDiagnostic("processes", $"Prefab processes={processPrefabCount}, accepted recipes={recipesAccepted}, reduced raw recipe groups={rawRecipeGroupsReduced}, intermediate resources={intermediateResources.Count}, skipped unknown output={processSkippedUnknownOutputCount}, skipped no input={processSkippedNoInputCount}, skipped same-resource recipes={processSkippedSameResourceCount}, output resources={recipesByOutput.Count}.", detailedDiagnostics);

                var productionPerMonthByResource = new Dictionary<Resource, int>();
                var inputsByOutput = new Dictionary<Resource, Dictionary<Resource, int>>();
                var productionValuesByChain = new Dictionary<CityProductionStatisticSystem.ProductionChain, CityProductionStatisticSystem.ProductionChainValue>();
                CityProductionStatisticSystem productionStatistics = World.GetExistingSystemManaged<CityProductionStatisticSystem>();
                int productionChainCount = 0;
                if (productionStatistics != null)
                {
                    try
                    {
                var chains = productionStatistics.GetProductionChains();
                if (chains.IsCreated)
                {
                    using (NativeArray<CityProductionStatisticSystem.ProductionChain> keys = chains.GetKeyArray(Allocator.Temp))
                    {
                        productionChainCount = keys.Length;
                        foreach (CityProductionStatisticSystem.ProductionChain chain in keys)
                        {
                            CityProductionStatisticSystem.ProductionChainValue value = chains[chain];
                            productionValuesByChain[chain] = value;
                            if (value.m_Produce > 0 && resourceRows.ContainsKey(chain.m_Produce))
                            {
                                productionPerMonthByResource.TryGetValue(chain.m_Produce, out int total);
                                productionPerMonthByResource[chain.m_Produce] = total + value.m_Produce;
                                if (!inputsByOutput.TryGetValue(chain.m_Produce, out Dictionary<Resource, int> inputs))
                                    inputsByOutput[chain.m_Produce] = inputs = new Dictionary<Resource, int>();
                                AddObservedInput(inputs, chain.m_Consume1, value.m_Consume1);
                                AddObservedInput(inputs, chain.m_Consume2, value.m_Consume2);
                            }
                        }
                    }
                    }
                    }
                    catch (Exception exception)
                    {
                        LogCatalogDiagnostic("statistics", "Lookup failed: " + exception, true);
                    }
                }
                LogCatalogDiagnostic("statistics", $"System ready={productionStatistics != null}, chains={productionChainCount}, observed output resources={productionPerMonthByResource.Count}.", detailedDiagnostics);

            var asMaterialPerMonth = new Dictionary<Resource, int>();
            var retailSellsPerMonth = new Dictionary<Resource, int>();
            float atStoresShare = 1f;
            if (productionStatistics != null)
            {
                CitySystem citySystem = World.GetExistingSystemManaged<CitySystem>();
                if (citySystem != null && EntityManager.Exists(citySystem.City) && EntityManager.HasComponent<Population>(citySystem.City))
                {
                    int population = EntityManager.GetComponentData<Population>(citySystem.City).m_Population;
                    const float defaultTrafficReduction = 0.0004f;
                    const float defaultInPersonShoppingScale = 14f;
                    const float defaultInPersonShoppingOffset = 3f;
                    float trafficPopulation = Mathf.Sqrt(defaultTrafficReduction * population);
                    atStoresShare = Mathf.Clamp01(defaultInPersonShoppingScale /
                        Mathf.Max(1f, trafficPopulation * (trafficPopulation + defaultInPersonShoppingOffset)));
                }
            }
            if (productionStatistics != null)
            {
                NativeArray<int2> consumptionProductions = productionStatistics.GetConsumptionProductions();
                foreach (KeyValuePair<Resource, EconomyResourceAmount> pair in resourceRows)
                {
                    int resourceIndex = EconomyUtils.GetResourceIndex(pair.Key);
                    asMaterialPerMonth[pair.Key] = resourceIndex >= 0 && resourceIndex < consumptionProductions.Length ? consumptionProductions[resourceIndex].x : 0;
                    retailSellsPerMonth[pair.Key] = productionStatistics.GetCityResourceUsages(CityProductionStatisticSystem.CityResourceUsage.Consumer.Citizens, pair.Key);
                }
            }
            var industrialStored = new Dictionary<Resource, int>();
            var warehouseStored = new Dictionary<Resource, int>();
            var retailStored = new Dictionary<Resource, int>();
            var cargoTerminalStored = new Dictionary<Resource, int>();
            AccumulateStoredResources(m_IndustrialStockQuery, industrialStored);
            AccumulateStoredResources(m_WarehouseStockQuery, warehouseStored);
            AccumulateStoredResources(m_RetailStockQuery, retailStored);
            AccumulateStoredResources(m_CargoTerminalStockQuery, cargoTerminalStored);

            BudgetSystem budget = World.GetExistingSystemManaged<BudgetSystem>();
            LogCatalogDiagnostic("budget", $"System ready={budget != null}, has data={budget != null && budget.HasData}.", detailedDiagnostics);
            CityStatisticsSystem cityStatistics = World.GetExistingSystemManaged<CityStatisticsSystem>();
            var extractorCompaniesByResource = new Dictionary<Resource, int>();
            var extractorWorkersByResource = new Dictionary<Resource, int>();
            using (NativeArray<Entity> extractorCompanies = m_ExtractorCompanyQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity company in extractorCompanies)
                {
                    Entity prefab = EntityManager.GetComponentData<PrefabRef>(company).m_Prefab;
                    if (!EntityManager.Exists(prefab) || !EntityManager.HasComponent<IndustrialProcessData>(prefab))
                        continue;
                    Resource output = EntityManager.GetComponentData<IndustrialProcessData>(prefab).m_Output.m_Resource;
                    if (!resourceRows.ContainsKey(output))
                        continue;
                    extractorCompaniesByResource.TryGetValue(output, out int companyCount);
                    extractorCompaniesByResource[output] = companyCount + 1;
                    extractorWorkersByResource.TryGetValue(output, out int workerCount);
                    extractorWorkersByResource[output] = workerCount + EntityManager.GetBuffer<Employee>(company, true).Length;
                }
            }
            LogCatalogDiagnostic("extractors", $"Active extractor companies={m_ExtractorCompanyQuery.CalculateEntityCount()}, output resources={extractorCompaniesByResource.Count}.", detailedDiagnostics);
            var processingCompaniesByResource = new Dictionary<Resource, int>();
            var processingWorkersByResource = new Dictionary<Resource, int>();
            using (NativeArray<Entity> processingCompanies = m_ProcessingCompanyQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity company in processingCompanies)
                {
                    Entity prefab = EntityManager.GetComponentData<PrefabRef>(company).m_Prefab;
                    if (!EntityManager.Exists(prefab) || !EntityManager.HasComponent<IndustrialProcessData>(prefab))
                        continue;
                    Resource output = EntityManager.GetComponentData<IndustrialProcessData>(prefab).m_Output.m_Resource;
                    if (!resourceRows.ContainsKey(output))
                        continue;
                    processingCompaniesByResource.TryGetValue(output, out int companyCount);
                    processingCompaniesByResource[output] = companyCount + 1;
                    processingWorkersByResource.TryGetValue(output, out int workerCount);
                    processingWorkersByResource[output] = workerCount + EntityManager.GetBuffer<Employee>(company, true).Length;
                }
            }
            int budgetTimberCompanies = budget != null && budget.HasData ? budget.GetCompanyCount(false, Resource.Timber) : -1;
            int budgetTimberWorkers = budget != null && budget.HasData ? budget.GetCompanyWorkers(false, Resource.Timber).x : -1;
            processingCompaniesByResource.TryGetValue(Resource.Timber, out int timberCompanies);
            processingWorkersByResource.TryGetValue(Resource.Timber, out int timberWorkers);
            LogCatalogDiagnostic("processing-companies", $"Industrial entities={m_ProcessingCompanyQuery.CalculateEntityCount()}, output resources={processingCompaniesByResource.Count}; Timber direct={timberCompanies}/{timberWorkers}, BudgetSystem={budgetTimberCompanies}/{budgetTimberWorkers}.", detailedDiagnostics);
            var production = new List<EconomyProductionRow>();
            foreach (KeyValuePair<Resource, EconomyResourceAmount> pair in resourceRows)
            {
                Resource resource = pair.Key;
                int workers = 0;
                int companies = 0;
                processingWorkersByResource.TryGetValue(resource, out workers);
                processingCompaniesByResource.TryGetValue(resource, out companies);
                if (extractorWorkersByResource.TryGetValue(resource, out int extractorWorkers))
                    workers += extractorWorkers;
                if (extractorCompaniesByResource.TryGetValue(resource, out int extractorCompaniesForResource))
                    companies += extractorCompaniesForResource;
                if (cityStatistics != null && EconomyUtils.IsOfficeResource(resource))
                {
                    int resourceIndex = EconomyUtils.GetResourceIndex(resource);
                    workers = cityStatistics.GetStatisticValue(StatisticType.OfficeWorkers, resourceIndex);
                    companies = cityStatistics.GetStatisticValue(StatisticType.OfficeCount, resourceIndex);
                }
                recipesByOutput.TryGetValue(resource, out List<EconomyRecipe> recipes);
                productionPerMonthByResource.TryGetValue(resource, out int productionPerMonth);
                int retailSalesForTrade = retailSellsPerMonth.TryGetValue(resource, out int measuredRetailSales) ? measuredRetailSales : -1;
                int netTrade = productionStatistics != null
                    ? productionStatistics.GetCityResourceUsages(CityProductionStatisticSystem.CityResourceUsage.Consumer.ImportExport, resource)
                    : 0;
                int tradeImports = netTrade > 0 ? netTrade : 0;
                int tradeExports = netTrade < 0 ? -netTrade : 0;
                int atStoresPerMonth = retailSalesForTrade >= 0 ? Mathf.RoundToInt(retailSalesForTrade * atStoresShare) : -1;
                int onlinePerMonth = retailSalesForTrade >= 0 ? retailSalesForTrade - atStoresPerMonth : -1;
                inputsByOutput.TryGetValue(resource, out Dictionary<Resource, int> observedInputs);
                var used = new List<EconomyResourceAmount>();
                var inputResources = new List<EconomyResourceAmount>();
                var inputOrder = new HashSet<Resource>();
                if (recipes != null)
                {
                    foreach (EconomyRecipe recipe in recipes)
                    {
                        foreach (EconomyResourceAmount input in recipe.inputs)
                        {
                            Resource inputResource = (Resource)Enum.Parse(typeof(Resource), input.name);
                            if (inputOrder.Add(inputResource))
                                inputResources.Add(new EconomyResourceAmount { name = input.name, icon = input.icon, amount = 0 });
                        }
                    }
                }
                if (observedInputs != null)
                    foreach (EconomyResourceAmount input in inputResources)
                        if (observedInputs.TryGetValue((Resource)Enum.Parse(typeof(Resource), input.name), out int total))
                            input.amount = total;
                used.AddRange(inputResources);
                if (recipes != null)
                {
                    foreach (EconomyRecipe recipe in recipes)
                        recipe.resourcesUsedPerMonth = GetRecipeInputsUsed(resource, recipe, productionValuesByChain);
                }
                string resourceCategory = resourceCategories.TryGetValue(resource, out string category)
                    ? category
                    : GetFallbackResourceCategory(resourceData[resource]);
                production.Add(new EconomyProductionRow
                {
                    resource = resource.ToString(),
                    name = pair.Value.name,
                    icon = pair.Value.icon,
                    consumer = consumers[resource],
                    category = resourceCategory,
                    categoryOrder = GetResourceCategoryOrder(resourceCategory),
                    productionPerMonth = productionStatistics != null && productionPerMonthByResource.ContainsKey(resource) ? productionPerMonth : -1,
                    asMaterialPerMonth = asMaterialPerMonth.TryGetValue(resource, out int materialUse) ? materialUse : -1,
                    retailSellsPerMonth = retailSalesForTrade,
                    importPerMonth = productionStatistics != null ? tradeImports : -1,
                    exportPerMonth = productionStatistics != null ? tradeExports : -1,
                    atStoresPerMonth = atStoresPerMonth,
                    onlinePerMonth = onlinePerMonth,
                    industrialUnitPrice = resourceData[resource].m_Price.x,
                    retailUnitPrice = resourceData[resource].m_Price.x + resourceData[resource].m_Price.y,
                    buyTradeCostPerUnit = tradeCosts.TryGetValue(resource, out float buyCost) ? buyCost : 0f,
                    sellTradeCostPerUnit = sellTradeCosts.TryGetValue(resource, out float sellCost) ? sellCost : 0f,
                    warehouseStored = warehouseStored.TryGetValue(resource, out int warehouseAmount) ? warehouseAmount : 0,
                    industrialStored = industrialStored.TryGetValue(resource, out int industryAmount) ? industryAmount : 0,
                    retailStored = retailStored.TryGetValue(resource, out int retailAmount) ? retailAmount : 0,
                    cargoTerminalStored = cargoTerminalStored.TryGetValue(resource, out int terminalAmount) ? terminalAmount : 0,
                    workers = workers,
                    companies = companies,
                    recipes = recipes == null ? Array.Empty<EconomyRecipe>() : recipes.ToArray(),
                    resourcesUsedPerMonth = used.ToArray()
                });
            }

                if (monthTransition && date != DateTime.MinValue)
                    LogCatalogDiagnostic("trade-history", $"Calendar month changed to {date:yyyy-MM}; month totals reset by EconomyMonthlyCollectorSystem.");
                int rowsWithIcons = 0;
                int rowsWithRecipes = 0;
                foreach (EconomyProductionRow row in production)
                {
                    if (!string.IsNullOrEmpty(row.icon)) rowsWithIcons++;
                    if (row.recipes != null && row.recipes.Length > 0) rowsWithRecipes++;
                }
                if (m_DialogOpen.value)
                {
                    string productionJson = SerializeProductionRows(production);
                    string tradeJson = SerializeTradeRows(production);
                    LogCatalogDiagnostic("production", $"Serialized {production.Count} rows into {productionJson.Length} chars; JSON starts '{productionJson.Substring(0, Math.Min(80, productionJson.Length))}'; rows with icons={rowsWithIcons}, rows with recipes={rowsWithRecipes}; publishing productionRows.", detailedDiagnostics);
                    m_ProductionRows.Update(productionJson);
                    m_ThisMonthProductionRows.Update(SerializeProductionRows(GetMonthlyProductionRows(production, false)));
                    m_LastMonthProductionRows.Update(SerializeProductionRows(GetMonthlyProductionRows(production, true)));
                    m_TradeRows.Update(tradeJson);
                    m_ThisMonthTradeRows.Update(SerializeTradeRows(GetMonthlyTradeRows(production, false)));
                    m_LastTradeRows.Update(SerializeTradeRows(GetMonthlyTradeRows(production, true)));
                    UpdateTradeMonthLabel(date, Mod.Settings?.TradePeriod);
                    m_HasPublishedCatalog = true;
                    LogCatalogDiagnostic("publish", $"Published prices={prices.Count}, production={production.Count}, processPrefabs={processPrefabCount}, observedOutputs={productionPerMonthByResource.Count}.", detailedDiagnostics);
                }
                else
                    LogCatalogDiagnostic("trade-history", $"Captured monthly Trade snapshot in the city's serializable data buffer: rows={production.Count}, month-transition={monthTransition}.", detailedDiagnostics);
            }
            catch (Exception exception)
            {
                LogCatalogDiagnostic("exception", "Catalog refresh failed: " + exception, true);
            }
        }

        private void LogCatalogDiagnostic(string stage, string message, bool detailed = false)
        {
            if (!detailed && m_LastCatalogDiagnostics.TryGetValue(stage, out string previous) && message == previous)
                return;

            m_LastCatalogDiagnostics[stage] = message;
            Mod.Log.Info($"Catalog/{stage}: {message}");
        }

        private void UpdatePauseRefresh()
        {
            float now = UnityEngine.Time.realtimeSinceStartup;
            SimulationSystem simulation = World.GetExistingSystemManaged<SimulationSystem>();
            if (m_RestorePauseAfterRefresh && now >= m_RestorePauseAt)
            {
                if (m_DialogOpen.value)
                    RefreshCatalog(detailedDiagnostics: true);
                if (simulation != null)
                    simulation.selectedSpeed = 0f;
                m_RestorePauseAfterRefresh = false;
                Mod.Log.Info("Paused-dialog refresh completed; restored the paused state.");
            }

            if (!m_DialogOpen.value)
            {
                m_PauseRefreshIssuedForOpen = false;
                m_OpenPauseCheckUntil = 0f;
                return;
            }
            if (m_PauseRefreshIssuedForOpen || simulation == null || simulation.loadingProgress < 1f)
                return;

            TimeUISystem timeUi = World.GetExistingSystemManaged<TimeUISystem>();
            if (timeUi == null)
                return;
            if (m_OpenPauseCheckUntil <= 0f)
                m_OpenPauseCheckUntil = now + 3f;
            if (!timeUi.IsPaused())
            {
                if (now >= m_OpenPauseCheckUntil)
                    m_PauseRefreshIssuedForOpen = true;
                return;
            }

            m_PauseRefreshIssuedForOpen = true;
            m_OpenPauseCheckUntil = 0f;

            float speedToRestore = Mathf.Pow(2f, Mathf.Clamp(timeUi.GetSimulationSpeed(), 0, 2));
            simulation.selectedSpeed = speedToRestore;
            m_RestorePauseAfterRefresh = true;
            m_RestorePauseAt = now + 1f;
            Mod.Log.Info($"Game was paused when the dialog opened; temporarily resumed at speed {speedToRestore} for one second.");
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

        private void ReportUiDiagnostic(string message)
        {
            if (string.IsNullOrWhiteSpace(message) || message == m_LastUiDiagnostic)
                return;

            m_LastUiDiagnostic = message;
            Mod.Log.Info("UI: " + message);
        }

        private static string SerializePriceRows(List<EconomyPriceRow> rows)
        {
            var json = new StringBuilder("{\"rows\":[");
            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0) json.Append(',');
                EconomyPriceRow row = rows[i];
                json.Append("{\"resource\":"); AppendJsonString(json, row.resource);
                json.Append(",\"name\":"); AppendJsonString(json, row.name);
                json.Append(",\"icon\":"); AppendJsonString(json, row.icon);
                json.Append(",\"consumer\":").Append(row.consumer ? "true" : "false");
                json.Append(",\"category\":"); AppendJsonString(json, row.category);
                json.Append(",\"categoryOrder\":").Append(row.categoryOrder);
                json.Append(",\"currentPrice\":").Append(JsonNumber(row.currentPrice));
                json.Append(",\"initialPrice\":").Append(JsonNumber(row.initialPrice));
                json.Append(",\"markup\":").Append(JsonNumber(row.markup));
                json.Append(",\"tradeCost\":").Append(JsonNumber(row.tradeCost));
                json.Append('}');
            }
            return json.Append("]}").ToString();
        }

        private static string SerializeProductionRows(List<EconomyProductionRow> rows)
        {
            var json = new StringBuilder("{\"rows\":[");
            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0) json.Append(',');
                EconomyProductionRow row = rows[i];
                json.Append("{\"resource\":"); AppendJsonString(json, row.resource);
                json.Append(",\"name\":"); AppendJsonString(json, row.name);
                json.Append(",\"icon\":"); AppendJsonString(json, row.icon);
                json.Append(",\"consumer\":").Append(row.consumer ? "true" : "false");
                json.Append(",\"category\":"); AppendJsonString(json, row.category);
                json.Append(",\"categoryOrder\":").Append(row.categoryOrder.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"productionPerMonth\":").Append(row.productionPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"asMaterialPerMonth\":").Append(row.asMaterialPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"retailSellsPerMonth\":").Append(row.retailSellsPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"importPerMonth\":").Append(row.importPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"exportPerMonth\":").Append(row.exportPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"atStoresPerMonth\":").Append(row.atStoresPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"onlinePerMonth\":").Append(row.onlinePerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"warehouseStored\":").Append(row.warehouseStored.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"industrialStored\":").Append(row.industrialStored.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"retailStored\":").Append(row.retailStored.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"cargoTerminalStored\":").Append(row.cargoTerminalStored.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"workers\":").Append(row.workers.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"companies\":").Append(row.companies.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"inputResources\":[");
                for (int inputIndex = 0; row.inputResources != null && inputIndex < row.inputResources.Length; inputIndex++)
                {
                    if (inputIndex > 0) json.Append(',');
                    AppendJsonResourceAmount(json, row.inputResources[inputIndex]);
                }
                json.Append(']');
                json.Append(",\"recipes\":[");
                for (int recipeIndex = 0; row.recipes != null && recipeIndex < row.recipes.Length; recipeIndex++)
                {
                    if (recipeIndex > 0) json.Append(',');
                    EconomyRecipe recipe = row.recipes[recipeIndex];
                    json.Append("{\"inputs\":[");
                    for (int inputIndex = 0; recipe.inputs != null && inputIndex < recipe.inputs.Length; inputIndex++)
                    {
                        if (inputIndex > 0) json.Append(',');
                        AppendJsonResourceAmount(json, recipe.inputs[inputIndex]);
                    }
                    json.Append("],\"output\":").Append(recipe.output.ToString(CultureInfo.InvariantCulture));
                    json.Append(",\"productionPerMonthPerWorker\":").Append(recipe.productionPerMonthPerWorker.ToString(CultureInfo.InvariantCulture));
                    json.Append(",\"resourcesUsedPerMonth\":[");
                    for (int usedIndex = 0; recipe.resourcesUsedPerMonth != null && usedIndex < recipe.resourcesUsedPerMonth.Length; usedIndex++)
                    {
                        if (usedIndex > 0) json.Append(',');
                        AppendJsonResourceAmount(json, recipe.resourcesUsedPerMonth[usedIndex]);
                    }
                    json.Append("]}");
                }
                json.Append("],\"resourcesUsedPerMonth\":[");
                for (int inputIndex = 0; row.resourcesUsedPerMonth != null && inputIndex < row.resourcesUsedPerMonth.Length; inputIndex++)
                {
                    if (inputIndex > 0) json.Append(',');
                    AppendJsonResourceAmount(json, row.resourcesUsedPerMonth[inputIndex]);
                }
                json.Append("]}");
            }
            return json.Append("]}").ToString();
        }

        private static string SerializeTradeRows(List<EconomyProductionRow> rows)
        {
            var json = new StringBuilder("{\"rows\":[");
            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0) json.Append(',');
                EconomyProductionRow row = rows[i];
                json.Append("{\"resource\":"); AppendJsonString(json, row.resource);
                json.Append(",\"name\":"); AppendJsonString(json, row.name);
                json.Append(",\"icon\":"); AppendJsonString(json, row.icon);
                json.Append(",\"consumer\":").Append(row.consumer ? "true" : "false");
                json.Append(",\"category\":"); AppendJsonString(json, row.category);
                json.Append(",\"categoryOrder\":").Append(row.categoryOrder.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"productionPerMonth\":").Append(row.productionPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"importPerMonth\":").Append(row.importPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"exportPerMonth\":").Append(row.exportPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"asMaterialPerMonth\":").Append(row.asMaterialPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"retailSellsPerMonth\":").Append(row.retailSellsPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"atStoresPerMonth\":").Append(row.atStoresPerMonth.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"onlinePerMonth\":").Append(row.onlinePerMonth.ToString(CultureInfo.InvariantCulture));
                double outputValue = row.productionPerMonth > 0 ? row.productionPerMonth * row.industrialUnitPrice : 0;
                double importValue = row.importPerMonth > 0 ? row.importPerMonth * (row.industrialUnitPrice + row.buyTradeCostPerUnit) : 0;
                double exportValue = row.exportPerMonth > 0 ? row.exportPerMonth * Math.Max(0, row.industrialUnitPrice - row.sellTradeCostPerUnit) : 0;
                double materialValue = row.asMaterialPerMonth > 0 ? row.asMaterialPerMonth * (row.industrialUnitPrice + row.buyTradeCostPerUnit) : 0;
                double retailValue = row.retailSellsPerMonth > 0 ? row.retailSellsPerMonth * (row.retailUnitPrice + row.buyTradeCostPerUnit) : 0;
                double atStoresValue = row.atStoresPerMonth > 0 ? row.atStoresPerMonth * (row.retailUnitPrice + row.buyTradeCostPerUnit) : 0;
                double onlineValue = row.onlinePerMonth > 0 ? row.onlinePerMonth * (row.retailUnitPrice + row.buyTradeCostPerUnit) : 0;
                json.Append(",\"productionValue\":").Append(outputValue.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"importValue\":").Append(importValue.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"exportValue\":").Append(exportValue.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"asMaterialValue\":").Append(materialValue.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"retailSellsValue\":").Append(retailValue.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"atStoresValue\":").Append(atStoresValue.ToString(CultureInfo.InvariantCulture));
                json.Append(",\"onlineValue\":").Append(onlineValue.ToString(CultureInfo.InvariantCulture));
                json.Append('}');
            }
            return json.Append("]}").ToString();
        }

        private List<EconomyProductionRow> GetMonthlyTradeRows(List<EconomyProductionRow> averageRows, bool lastMonth)
        {
            EconomyMonthlyCollectorSystem collector = World.GetExistingSystemManaged<EconomyMonthlyCollectorSystem>();
            var rows = new List<EconomyProductionRow>(averageRows.Count);
            float atStoresShare = GetAtStoresShare();
            foreach (EconomyProductionRow average in averageRows)
            {
                Resource resource = (Resource)Enum.Parse(typeof(Resource), average.resource);
                EconomyMonthlyResourceTotals totals = default;
                bool hasTotals = collector != null && collector.TryGetTotals(resource, lastMonth, out totals);
                EconomyMonthlyCatalogSnapshot snapshot = default;
                bool hasSnapshot = collector != null && collector.TryGetCatalogSnapshot(resource, lastMonth, out snapshot);
                int atStores = hasTotals ? Mathf.RoundToInt(totals.retail * atStoresShare) : (lastMonth ? -1 : 0);
                rows.Add(new EconomyProductionRow
                {
                    resource = average.resource,
                    name = average.name,
                    icon = average.icon,
                    consumer = average.consumer,
                    category = average.category,
                    categoryOrder = average.categoryOrder,
                    productionPerMonth = hasTotals ? totals.production : (lastMonth ? -1 : 0),
                    importPerMonth = hasTotals ? totals.imports : (lastMonth ? -1 : 0),
                    exportPerMonth = hasTotals ? totals.exports : (lastMonth ? -1 : 0),
                    asMaterialPerMonth = hasTotals ? totals.material : (lastMonth ? -1 : 0),
                    retailSellsPerMonth = hasTotals ? totals.retail : (lastMonth ? -1 : 0),
                    atStoresPerMonth = hasTotals ? atStores : (lastMonth ? -1 : 0),
                    onlinePerMonth = hasTotals ? totals.retail - atStores : (lastMonth ? -1 : 0),
                    industrialUnitPrice = hasSnapshot ? snapshot.IndustrialPrice : (lastMonth ? 0 : average.industrialUnitPrice),
                    retailUnitPrice = hasSnapshot ? snapshot.IndustrialPrice + snapshot.RetailMarkup : (lastMonth ? 0 : average.retailUnitPrice),
                    buyTradeCostPerUnit = hasSnapshot ? snapshot.BuyTradeCost : (lastMonth ? 0 : average.buyTradeCostPerUnit),
                    sellTradeCostPerUnit = hasSnapshot ? snapshot.SellTradeCost : (lastMonth ? 0 : average.sellTradeCostPerUnit)
                });
            }
            return rows;
        }

        private List<EconomyProductionRow> GetMonthlyProductionRows(List<EconomyProductionRow> averageRows, bool lastMonth)
        {
            EconomyMonthlyCollectorSystem collector = World.GetExistingSystemManaged<EconomyMonthlyCollectorSystem>();
            var rows = new List<EconomyProductionRow>(averageRows.Count);
            foreach (EconomyProductionRow average in averageRows)
            {
                Resource resource = (Resource)Enum.Parse(typeof(Resource), average.resource);
                EconomyMonthlyResourceTotals totals = default;
                bool hasTotals = collector != null && collector.TryGetTotals(resource, lastMonth, out totals);
                EconomyMonthlyCatalogSnapshot snapshot = default;
                bool hasSnapshot = collector != null && collector.TryGetCatalogSnapshot(resource, lastMonth, out snapshot);
                EconomyResourceAmount[] inputs = new EconomyResourceAmount[average.inputResources?.Length ?? 0];
                for (int index = 0; index < inputs.Length; index++)
                {
                    EconomyResourceAmount input = average.inputResources[index];
                    int amount = 0;
                    if (collector != null)
                        collector.TryGetInputTotal(resource, (Resource)Enum.Parse(typeof(Resource), input.name), lastMonth, out amount);
                    inputs[index] = new EconomyResourceAmount { name = input.name, icon = input.icon, amount = amount };
                }
                var recipes = new EconomyRecipe[average.recipes?.Length ?? 0];
                for (int recipeIndex = 0; recipeIndex < recipes.Length; recipeIndex++)
                {
                    EconomyRecipe recipe = average.recipes[recipeIndex];
                    var recipeInputs = new EconomyResourceAmount[recipe.inputs?.Length ?? 0];
                    for (int inputIndex = 0; inputIndex < recipeInputs.Length; inputIndex++)
                    {
                        EconomyResourceAmount input = recipe.inputs[inputIndex];
                        int amount = 0;
                        if (collector != null)
                            collector.TryGetInputTotal(resource, (Resource)Enum.Parse(typeof(Resource), input.name), lastMonth, out amount);
                        recipeInputs[inputIndex] = new EconomyResourceAmount { name = input.name, icon = input.icon, amount = amount };
                    }
                    recipes[recipeIndex] = new EconomyRecipe
                    {
                        inputs = recipe.inputs,
                        output = recipe.output,
                        productionPerMonthPerWorker = recipe.productionPerMonthPerWorker,
                        resourcesUsedPerMonth = recipeInputs
                    };
                }
                rows.Add(new EconomyProductionRow
                {
                    resource = average.resource,
                    name = average.name,
                    icon = average.icon,
                    consumer = average.consumer,
                    category = average.category,
                    categoryOrder = average.categoryOrder,
                    productionPerMonth = hasTotals ? totals.production : (lastMonth ? -1 : 0),
                    asMaterialPerMonth = hasTotals ? totals.material : (lastMonth ? -1 : 0),
                    retailSellsPerMonth = hasTotals ? totals.retail : (lastMonth ? -1 : 0),
                    importPerMonth = hasTotals ? totals.imports : (lastMonth ? -1 : 0),
                    exportPerMonth = hasTotals ? totals.exports : (lastMonth ? -1 : 0),
                    atStoresPerMonth = average.atStoresPerMonth,
                    onlinePerMonth = average.onlinePerMonth,
                    warehouseStored = hasSnapshot ? snapshot.warehouseStock : (lastMonth ? -1 : average.warehouseStored),
                    industrialStored = hasSnapshot ? snapshot.industrialStock : (lastMonth ? -1 : average.industrialStored),
                    retailStored = hasSnapshot ? snapshot.retailStock : (lastMonth ? -1 : average.retailStored),
                    cargoTerminalStored = hasSnapshot ? snapshot.cargoTerminalStock : (lastMonth ? -1 : average.cargoTerminalStored),
                    workers = average.workers,
                    companies = average.companies,
                    recipes = recipes,
                    resourcesUsedPerMonth = inputs,
                    inputResources = inputs
                });
            }
            return rows;
        }

        private List<EconomyPriceRow> GetMonthlyPriceRows(List<EconomyPriceRow> averageRows, bool lastMonth)
        {
            EconomyMonthlyCollectorSystem collector = World.GetExistingSystemManaged<EconomyMonthlyCollectorSystem>();
            var rows = new List<EconomyPriceRow>(averageRows.Count);
            foreach (EconomyPriceRow average in averageRows)
            {
                Resource resource = (Resource)Enum.Parse(typeof(Resource), average.resource);
                EconomyMonthlyCatalogSnapshot snapshot = default;
                bool hasSnapshot = collector != null && collector.TryGetCatalogSnapshot(resource, lastMonth, out snapshot);
                rows.Add(new EconomyPriceRow
                {
                    resource = average.resource,
                    name = average.name,
                    icon = average.icon,
                    consumer = average.consumer,
                    category = average.category,
                    categoryOrder = average.categoryOrder,
                    currentPrice = hasSnapshot ? snapshot.IndustrialPrice + snapshot.RetailMarkup : (lastMonth ? -1 : average.currentPrice),
                    initialPrice = hasSnapshot ? snapshot.IndustrialPrice : (lastMonth ? -1 : average.initialPrice),
                    markup = hasSnapshot ? snapshot.RetailMarkup : (lastMonth ? -1 : average.markup),
                    tradeCost = hasSnapshot ? snapshot.BuyTradeCost : (lastMonth ? -1 : average.tradeCost)
                });
            }
            return rows;
        }

        private float GetAtStoresShare()
        {
            CitySystem citySystem = World.GetExistingSystemManaged<CitySystem>();
            if (citySystem == null || !EntityManager.Exists(citySystem.City) || !EntityManager.HasComponent<Population>(citySystem.City)) return 1f;
            int population = EntityManager.GetComponentData<Population>(citySystem.City).m_Population;
            const float trafficReduction = 0.0004f;
            const float inPersonScale = 14f;
            const float inPersonOffset = 3f;
            float trafficPopulation = Mathf.Sqrt(trafficReduction * population);
            return Mathf.Clamp01(inPersonScale / Mathf.Max(1f, trafficPopulation * (trafficPopulation + inPersonOffset)));
        }

        private static List<EconomyProductionRow> CreateEmptyTradeRows(List<EconomyProductionRow> currentRows)
        {
            var rows = new List<EconomyProductionRow>(currentRows.Count);
            foreach (EconomyProductionRow current in currentRows)
            {
                rows.Add(new EconomyProductionRow
                {
                    resource = current.resource,
                    name = current.name,
                    icon = current.icon,
                    consumer = current.consumer,
                    category = current.category,
                    categoryOrder = current.categoryOrder,
                    productionPerMonth = -1,
                    importPerMonth = -1,
                    exportPerMonth = -1,
                    asMaterialPerMonth = -1,
                    retailSellsPerMonth = -1,
                    atStoresPerMonth = -1,
                    onlinePerMonth = -1
                });
            }
            return rows;
        }

        private static void AppendJsonResourceAmount(StringBuilder json, EconomyResourceAmount amount)
        {
            json.Append("{\"name\":"); AppendJsonString(json, amount.name);
            json.Append(",\"icon\":"); AppendJsonString(json, amount.icon);
            json.Append(",\"amount\":").Append(amount.amount.ToString(CultureInfo.InvariantCulture)).Append('}');
        }

        private static void AppendJsonString(StringBuilder json, string value)
        {
            if (value == null)
            {
                json.Append("null");
                return;
            }

            json.Append('"');
            foreach (char character in value)
            {
                switch (character)
                {
                    case '"': json.Append("\\\""); break;
                    case '\\': json.Append("\\\\"); break;
                    case '\b': json.Append("\\b"); break;
                    case '\f': json.Append("\\f"); break;
                    case '\n': json.Append("\\n"); break;
                    case '\r': json.Append("\\r"); break;
                    case '\t': json.Append("\\t"); break;
                    default:
                        if (character < 0x20)
                            json.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            json.Append(character);
                        break;
                }
            }
            json.Append('"');
        }

        private static string JsonNumber(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? "null"
                : value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static void AddRecipeInput(List<EconomyResourceAmount> inputs, ResourceStack stack, Dictionary<Resource, EconomyResourceAmount> resources)
        {
            if (stack.m_Amount <= 0 || !resources.TryGetValue(stack.m_Resource, out EconomyResourceAmount resource))
                return;

            inputs.Add(new EconomyResourceAmount { name = resource.name, icon = resource.icon, amount = stack.m_Amount });
        }

        private Dictionary<Resource, string> GetResourceCategories(PrefabSystem prefabSystem, Dictionary<Resource, ResourceData> resourceData)
        {
            var categories = new Dictionary<Resource, string>();
            using (NativeList<UIObjectInfo> categoryObjects = UIObjectInfo.GetSortedObjects(m_ResourceCategoryQuery, Allocator.Temp))
            {
                foreach (UIObjectInfo categoryObject in categoryObjects)
                {
                    UIResourceCategoryPrefab categoryPrefab = prefabSystem.GetPrefab<UIResourceCategoryPrefab>(categoryObject.prefabData);
                    string categoryName = NormalizeResourceCategory(categoryPrefab.name);
                    DynamicBuffer<UIGroupElement> elements = EntityManager.GetBuffer<UIGroupElement>(categoryObject.entity, true);
                    for (int i = 0; i < elements.Length; i++)
                    {
                        ResourcePrefab resourcePrefab = prefabSystem.GetPrefab<ResourcePrefab>(elements[i].m_Prefab);
                        Resource resource = EconomyUtils.GetResource(resourcePrefab.m_Resource);
                        if (resourceData.ContainsKey(resource))
                            categories[resource] = categoryName;
                    }
                }
            }

            foreach (KeyValuePair<Resource, ResourceData> pair in resourceData)
            {
                if (!categories.ContainsKey(pair.Key))
                    categories[pair.Key] = GetFallbackResourceCategory(pair.Value);
            }
            return categories;
        }

        private static string NormalizeResourceCategory(string categoryName)
        {
            if (categoryName.IndexOf("raw", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Raw Resources";
            if (categoryName.IndexOf("immaterial", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Immaterial Goods";
            if (categoryName.IndexOf("processed", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Processed Goods";
            return categoryName;
        }

        private static string GetFallbackResourceCategory(ResourceData resource)
        {
            if (resource.m_IsMaterial)
                return "Raw Resources";
            return resource.m_Weight <= 0f ? "Immaterial Goods" : "Processed Goods";
        }

        private static int GetResourceCategoryOrder(string category)
        {
            if (category == "Raw Resources") return 0;
            if (category == "Intermediate Goods") return 1;
            if (category == "Final Goods") return 2;
            if (category == "Immaterial Goods") return 3;
            return 4;
        }

        private static EconomyResourceAmount[] GetRecipeInputsUsed(
            Resource output,
            EconomyRecipe recipe,
            Dictionary<CityProductionStatisticSystem.ProductionChain, CityProductionStatisticSystem.ProductionChainValue> productionValues)
        {
            var expectedInputs = new HashSet<Resource>();
            foreach (EconomyResourceAmount input in recipe.inputs)
                expectedInputs.Add((Resource)Enum.Parse(typeof(Resource), input.name));

            var observed = new Dictionary<Resource, int>();
            foreach (KeyValuePair<CityProductionStatisticSystem.ProductionChain, CityProductionStatisticSystem.ProductionChainValue> pair in productionValues)
            {
                CityProductionStatisticSystem.ProductionChain chain = pair.Key;
                if (chain.m_Produce != output || pair.Value.m_Produce <= 0)
                    continue;

                var chainInputs = new HashSet<Resource>();
                if (chain.m_Consume1 != Resource.NoResource) chainInputs.Add(chain.m_Consume1);
                if (chain.m_Consume2 != Resource.NoResource) chainInputs.Add(chain.m_Consume2);
                if (!expectedInputs.SetEquals(chainInputs))
                    continue;

                AddObservedInput(observed, chain.m_Consume1, pair.Value.m_Consume1);
                AddObservedInput(observed, chain.m_Consume2, pair.Value.m_Consume2);
            }

            var result = new List<EconomyResourceAmount>();
            foreach (EconomyResourceAmount recipeInput in recipe.inputs)
            {
                Resource inputResource = (Resource)Enum.Parse(typeof(Resource), recipeInput.name);
                observed.TryGetValue(inputResource, out int amount);
                result.Add(new EconomyResourceAmount { name = recipeInput.name, icon = recipeInput.icon, amount = amount });
            }
            return result.ToArray();
        }

        private static void AddObservedInput(Dictionary<Resource, int> inputs, Resource resource, int amount)
        {
            if (resource == Resource.NoResource || amount <= 0)
                return;
            inputs.TryGetValue(resource, out int current);
            inputs[resource] = current + amount;
        }

        private Dictionary<Resource, float> GetAverageTradeCosts(bool useSellCost = false)
        {
            var totals = new Dictionary<Resource, float>();
            var counts = new Dictionary<Resource, int>();
            using (NativeArray<Entity> entities = m_TradeCostQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity entity in entities)
                {
                    DynamicBuffer<TradeCost> costs = EntityManager.GetBuffer<TradeCost>(entity, true);
                    for (int i = 0; i < costs.Length; i++)
                    {
                        TradeCost cost = costs[i];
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

        private void ToggleDialog()
        {
            SetDialogOpen(!(Mod.Settings?.DialogOpen ?? m_DialogOpen.value));
        }

        private void SetDialogOpen(bool isOpen)
        {
            if (Mod.Settings == null)
                return;

            Mod.Settings.DialogOpen = isOpen;
            Mod.Settings.ApplyAndSave();
            m_DialogOpen.Update(isOpen);
            if (isOpen)
            {
                m_PauseRefreshIssuedForOpen = false;
                m_OpenPauseCheckUntil = 0f;
                Mod.Log.Info("Dialog open requested; refreshing catalog with detailed diagnostics.");
                RefreshCatalog(detailedDiagnostics: true);
            }
        }

        private void RefreshFromUi()
        {
            if (!m_DialogOpen.value)
            {
                Mod.Log.Info("Manual refresh ignored because dialog is closed.");
                return;
            }
            Mod.Log.Info("Manual refresh requested.");
            RefreshCatalog(detailedDiagnostics: true);
        }

        private void SetRealtime(bool value)
        {
            if (Mod.Settings == null)
                return;

            Mod.Settings.Realtime = value;
            Mod.Settings.ApplyAndSave();
            m_Realtime.Update(value);
            m_NextRealtimeRefresh = UnityEngine.Time.realtimeSinceStartup + 3f;
            Mod.Log.Info("Realtime updates " + (value ? "enabled." : "disabled."));
            if (value && m_DialogOpen.value)
                RefreshCatalog(detailedDiagnostics: true);
        }

        private void SetTradePeriod(string value)
        {
            if (Mod.Settings == null || (value != "average" && value != "this" && value != "last"))
                return;

            Mod.Settings.TradePeriod = value;
            Mod.Settings.ApplyAndSave();
            m_TradePeriod.Update(value);
            TimeSystem timeSystem = World.GetExistingSystemManaged<TimeSystem>();
            DateTime date = timeSystem != null ? timeSystem.GetCurrentDateTime() : DateTime.MinValue;
            if (m_DialogOpen.value)
                UpdateTradeMonthLabel(date, value);
            if (m_DialogOpen.value)
                RefreshCatalog();
        }

        private void UpdateTradeMonthLabel(DateTime currentDate, string period)
        {
            string label = FormatTradeMonthLabel(currentDate, period);
            if (label == m_LastTradeMonthLabel)
                return;
            m_LastTradeMonthLabel = label;
            m_TradeMonthLabel.Update(label);
        }

        private static string FormatTradeMonthLabel(DateTime currentDate, string period)
        {
            if (period == "average")
                return "Average";
            if (currentDate == DateTime.MinValue)
                return period == "last" ? "Last Month" : "This Month";
            DateTime displayDate = period == "last" ? currentDate.AddMonths(-1) : currentDate;
            return displayDate.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        }

        private void SetActiveTab(string value)
        {
            if (Mod.Settings == null || !IsValidTab(value))
                return;

            Mod.Settings.ActiveTab = value;
            Mod.Settings.ApplyAndSave();
            m_ActiveTab.Update(value);
        }

        private static bool IsValidTab(string value)
        {
            return value == "production" || value == "prices" || value == "storage" || value == "trade";
        }

        private void SetResourceFilter(string value)
        {
            if (Mod.Settings == null || (value != "all" && value != "consumer" && value != "industrial"))
                return;

            Mod.Settings.ResourceFilter = value;
            Mod.Settings.ApplyAndSave();
            m_ResourceFilter.Update(value);
        }

        private void SetDialogPosition(string value)
        {
            string[] parts = value?.Split(',');
            if (Mod.Settings == null || parts == null || parts.Length != 3 ||
                !int.TryParse(parts[1], out int x) || !int.TryParse(parts[2], out int y))
                return;

            bool prices = parts[0] == "prices";
            bool production = parts[0] == "production";
            bool storage = parts[0] == "storage";
            bool trade = parts[0] == "trade";
            if (!prices && !production && !storage && !trade) return;
            int positionX = Math.Max(0, x);
            int positionY = Math.Max(0, y);
            if (prices)
            {
                Mod.Settings.PricesDialogX = positionX;
                Mod.Settings.PricesDialogY = positionY;
                m_PricesDialogX.Update(positionX);
                m_PricesDialogY.Update(positionY);
            }
            else if (production)
            {
                Mod.Settings.ProductionDialogX = positionX;
                Mod.Settings.ProductionDialogY = positionY;
                m_ProductionDialogX.Update(positionX);
                m_ProductionDialogY.Update(positionY);
            }
            else if (storage)
            {
                Mod.Settings.StorageDialogX = positionX;
                Mod.Settings.StorageDialogY = positionY;
                m_StorageDialogX.Update(positionX);
                m_StorageDialogY.Update(positionY);
            }
            else
            {
                Mod.Settings.TradeDialogX = positionX;
                Mod.Settings.TradeDialogY = positionY;
                m_TradeDialogX.Update(positionX);
                m_TradeDialogY.Update(positionY);
            }
            Mod.Settings.DialogX = positionX;
            Mod.Settings.DialogY = positionY;
            Mod.Settings.ApplyAndSave();
        }

        private void SetDialogSize(string value)
        {
            string[] parts = value?.Split(',');
            if (Mod.Settings == null || parts == null || parts.Length != 3 ||
                !int.TryParse(parts[1], out int width) || !int.TryParse(parts[2], out int height))
                return;

            bool prices = parts[0] == "prices";
            bool production = parts[0] == "production";
            bool storage = parts[0] == "storage";
            bool trade = parts[0] == "trade";
            if (!prices && !production && !storage && !trade) return;
            int dialogWidth = Math.Max(320, Math.Min(width, 4096));
            int dialogHeight = Math.Max(200, Math.Min(height, 4096));
            if (prices)
            {
                Mod.Settings.PricesDialogWidth = dialogWidth;
                Mod.Settings.PricesDialogHeight = dialogHeight;
                m_PricesDialogWidth.Update(dialogWidth);
                m_PricesDialogHeight.Update(dialogHeight);
            }
            else if (production)
            {
                Mod.Settings.ProductionDialogWidth = dialogWidth;
                Mod.Settings.ProductionDialogHeight = dialogHeight;
                m_ProductionDialogWidth.Update(dialogWidth);
                m_ProductionDialogHeight.Update(dialogHeight);
            }
            else if (storage)
            {
                Mod.Settings.StorageDialogWidth = dialogWidth;
                Mod.Settings.StorageDialogHeight = dialogHeight;
                m_StorageDialogWidth.Update(dialogWidth);
                m_StorageDialogHeight.Update(dialogHeight);
            }
            else
            {
                Mod.Settings.TradeDialogWidth = dialogWidth;
                Mod.Settings.TradeDialogHeight = dialogHeight;
                m_TradeDialogWidth.Update(dialogWidth);
                m_TradeDialogHeight.Update(dialogHeight);
            }
            Mod.Settings.DialogWidth = dialogWidth;
            Mod.Settings.DialogHeight = dialogHeight;
            Mod.Settings.ApplyAndSave();
        }

        private static void MigrateLegacyDialogGeometry(EconomyMakesSenseSettings settings)
        {
            if (settings == null || settings.DialogWidth < 0 || settings.DialogHeight < 0)
                return;

            bool migrated = false;
            if (settings.PricesDialogWidth < 0 && settings.PricesDialogHeight < 0)
            {
                settings.PricesDialogX = settings.DialogX;
                settings.PricesDialogY = settings.DialogY;
                settings.PricesDialogWidth = settings.DialogWidth;
                settings.PricesDialogHeight = settings.DialogHeight;
                migrated = true;
            }
            if (settings.ProductionDialogWidth < 0 && settings.ProductionDialogHeight < 0)
            {
                settings.ProductionDialogX = settings.DialogX;
                settings.ProductionDialogY = settings.DialogY;
                settings.ProductionDialogWidth = settings.DialogWidth;
                settings.ProductionDialogHeight = settings.DialogHeight;
                migrated = true;
            }
            if (settings.StorageDialogWidth < 0 && settings.StorageDialogHeight < 0)
            {
                settings.StorageDialogX = settings.DialogX;
                settings.StorageDialogY = settings.DialogY;
                settings.StorageDialogWidth = settings.DialogWidth;
                settings.StorageDialogHeight = settings.DialogHeight;
                migrated = true;
            }
            if (migrated)
                settings.ApplyAndSave();
        }
    }
}
