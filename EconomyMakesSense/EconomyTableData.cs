using System;

namespace EconomyMakesSense
{
    [Serializable]
    public sealed class EconomyPriceRows
    {
        public EconomyPriceRow[] rows = Array.Empty<EconomyPriceRow>();
    }

    [Serializable]
    public sealed class EconomyProductionRows
    {
        public EconomyProductionRow[] rows = Array.Empty<EconomyProductionRow>();
    }

    [Serializable]
    public sealed class EconomyPriceRow
    {
        public string resource;
        public string name;
        public string icon;
        public bool consumer;
        public string category;
        public int categoryOrder;
        public float currentPrice;
        public float initialPrice;
        public float markup;
        public float tradeCost = -1;
    }

    [Serializable]
    public sealed class EconomyProductionRow
    {
        public string resource;
        public string name;
        public string icon;
        public bool consumer;
        public string category;
        public int categoryOrder;
        public int productionPerMonth = -1;
        public int asMaterialPerMonth = -1;
        public int retailSellsPerMonth = -1;
        public int warehouseStored = -1;
        public int industrialStored = -1;
        public int retailStored = -1;
        public int cargoTerminalStored = -1;
        public int workers = -1;
        public int companies = -1;
        public EconomyRecipe[] recipes = Array.Empty<EconomyRecipe>();
        public EconomyResourceAmount[] resourcesUsedPerMonth = Array.Empty<EconomyResourceAmount>();
        public EconomyResourceAmount[] inputResources = Array.Empty<EconomyResourceAmount>();
    }

    [Serializable]
    public sealed class EconomyRecipe
    {
        public EconomyResourceAmount[] inputs = Array.Empty<EconomyResourceAmount>();
        public int output;
        public int productionPerMonthPerWorker;
        public EconomyResourceAmount[] resourcesUsedPerMonth = Array.Empty<EconomyResourceAmount>();
    }

    [Serializable]
    public sealed class EconomyResourceAmount
    {
        public string name;
        public string icon;
        public int amount;
    }
}
