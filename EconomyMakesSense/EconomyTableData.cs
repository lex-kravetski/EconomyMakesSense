using System;
using Colossal.Serialization.Entities;
using Game.Economy;
using Unity.Entities;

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
        public int importPerMonth = -1;
        public int exportPerMonth = -1;
        public int atStoresPerMonth = -1;
        public int onlinePerMonth = -1;
        public double productionValue;
        public double importValue;
        public double exportValue;
        public double asMaterialValue;
        public double retailSellsValue;
        public double atStoresValue;
        public double onlineValue;
        public float industrialUnitPrice;
        public float retailUnitPrice;
        public float buyTradeCostPerUnit;
        public float sellTradeCostPerUnit;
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

    public struct EconomyTradeSnapshot : IBufferElementData, ISerializable
    {
        public int monthKey;
        public Resource resource;
        public int productionPerMonth;
        public int importPerMonth;
        public int exportPerMonth;
        public int asMaterialPerMonth;
        public int retailSellsPerMonth;
        public int atStoresPerMonth;
        public int onlinePerMonth;

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(monthKey);
            writer.Write((int)resource);
            writer.Write(productionPerMonth);
            writer.Write(importPerMonth);
            writer.Write(exportPerMonth);
            writer.Write(asMaterialPerMonth);
            writer.Write(retailSellsPerMonth);
            writer.Write(atStoresPerMonth);
            writer.Write(onlinePerMonth);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.Read(out monthKey);
            reader.Read(out int resourceValue);
            resource = (Resource)resourceValue;
            reader.Read(out productionPerMonth);
            reader.Read(out importPerMonth);
            reader.Read(out exportPerMonth);
            reader.Read(out asMaterialPerMonth);
            reader.Read(out retailSellsPerMonth);
            reader.Read(out atStoresPerMonth);
            reader.Read(out onlinePerMonth);
        }
    }
}
