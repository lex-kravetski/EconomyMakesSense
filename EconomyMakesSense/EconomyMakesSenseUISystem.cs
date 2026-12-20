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
        private ValueBinding<string> m_ProductionRows;
        private ValueBinding<bool> m_Realtime;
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
            AddBinding(m_ProductionRows = new ValueBinding<string>("economymakessense", "productionRows", "[]"));
            AddBinding(m_Realtime = new ValueBinding<bool>("economymakessense", "realtime", settings?.Realtime ?? false));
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
            Mod.Log.Info($"UI bindings registered: pricesRows={m_PricesRows.value?.Length ?? 0} chars, productionRows={m_ProductionRows.value?.Length ?? 0} chars.");
        }

        protected override void OnUpdate()
        {
            base.OnUpdate();
            UpdatePauseRefresh();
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

        private void RefreshCatalog(bool detailedDiagnostics = false)
        {
            if (!m_DialogOpen.value)
            {
                LogCatalogDiagnostic("refresh", "Skipped data collection because dialog is closed.");
                return;
            }

            m_NextRealtimeRefresh = UnityEngine.Time.realtimeSinceStartup + 3f;
            try
            {
                LogCatalogDiagnostic("refresh", "Catalog refresh started.", detailedDiagnostics);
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
                try
                {
                    tradeCosts = GetAverageTradeCosts();
                }
                catch (Exception exception)
                {
                    tradeCosts = new Dictionary<Resource, float>();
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
                string pricesJson = SerializePriceRows(prices);
                LogCatalogDiagnostic("resources", $"Enum resources={enumResourceCount}, rows with icons={prices.Count}, missing prefabs/data={missingResourcePrefabCount}, skipped missing icons={missingIconCount}.", detailedDiagnostics);
                LogCatalogDiagnostic("prices", $"Serialized {prices.Count} rows into {pricesJson.Length} chars; JSON starts '{pricesJson.Substring(0, Math.Min(80, pricesJson.Length))}'; publishing pricesRows.", detailedDiagnostics);
                m_PricesRows.Update(pricesJson);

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
                    retailSellsPerMonth = retailSellsPerMonth.TryGetValue(resource, out int retailSales) ? retailSales : -1,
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

                string productionJson = SerializeProductionRows(production);
                int rowsWithIcons = 0;
                int rowsWithRecipes = 0;
                foreach (EconomyProductionRow row in production)
                {
                    if (!string.IsNullOrEmpty(row.icon)) rowsWithIcons++;
                    if (row.recipes != null && row.recipes.Length > 0) rowsWithRecipes++;
                }
                LogCatalogDiagnostic("production", $"Serialized {production.Count} rows into {productionJson.Length} chars; JSON starts '{productionJson.Substring(0, Math.Min(80, productionJson.Length))}'; rows with icons={rowsWithIcons}, rows with recipes={rowsWithRecipes}; publishing productionRows.", detailedDiagnostics);
                m_ProductionRows.Update(productionJson);
                m_HasPublishedCatalog = true;
                LogCatalogDiagnostic("publish", $"Published prices={prices.Count}, production={production.Count}, processPrefabs={processPrefabCount}, observedOutputs={productionPerMonthByResource.Count}.", detailedDiagnostics);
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

        private Dictionary<Resource, float> GetAverageTradeCosts()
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
                        if (cost.m_BuyCost <= 0 || cost.m_Resource == Resource.NoResource)
                            continue;
                        totals.TryGetValue(cost.m_Resource, out float total);
                        counts.TryGetValue(cost.m_Resource, out int count);
                        totals[cost.m_Resource] = total + cost.m_BuyCost;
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
            return value == "production" || value == "prices" || value == "storage";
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
            if (!prices && !production && parts[0] != "storage") return;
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
            else
            {
                Mod.Settings.StorageDialogX = positionX;
                Mod.Settings.StorageDialogY = positionY;
                m_StorageDialogX.Update(positionX);
                m_StorageDialogY.Update(positionY);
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
            if (!prices && !production && parts[0] != "storage") return;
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
            else
            {
                Mod.Settings.StorageDialogWidth = dialogWidth;
                Mod.Settings.StorageDialogHeight = dialogHeight;
                m_StorageDialogWidth.Update(dialogWidth);
                m_StorageDialogHeight.Update(dialogHeight);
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
