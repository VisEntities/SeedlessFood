/*
 * Copyright (c) 2026 Game4Freak.io. All rights reserved.
 * Licensed under the Game4Freak End User License Agreement (EULA).
 * https://game4freak.io/eula/
 */

using Newtonsoft.Json;
using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Seedless Food", "VisEntities", "1.0.5")]
    [Description("Prevents seeds from being produced when players eat, extract, or pick fruits and vegetables.")]

    public class SeedlessFood : RustPlugin
    {
        #region Fields

        private static SeedlessFood _plugin;
        private static Configuration _config;
        private HashSet<ulong> _playersConsuming = new HashSet<ulong>();
        private Dictionary<ulong, Vector3> _consumingPositions = new Dictionary<ulong, Vector3>();

        #endregion Fields

        #region Configuration

        private class Configuration
        {
            [JsonProperty("Version")]
            public string Version { get; set; }

            [JsonProperty("Block Seeds From (item shortnames)")]
            public List<string> BlockSeedsFrom { get; set; }

            [JsonProperty("Block Seeds When Extracting")]
            public bool BlockSeedsWhenExtracting { get; set; }

            [JsonProperty("Block Seeds When Picking")]
            public bool BlockSeedsWhenPicking { get; set; }
        }

        protected override void LoadConfig()
        {
            base.LoadConfig();
            _config = Config.ReadObject<Configuration>();

            if (string.Compare(_config.Version, Version.ToString()) < 0)
                UpdateConfig();

            SaveConfig();
        }

        protected override void LoadDefaultConfig()
        {
            _config = GetDefaultConfig();
        }

        protected override void SaveConfig()
        {
            Config.WriteObject(_config, true);
        }

        private void UpdateConfig()
        {
            PrintWarning("Config changes detected! Updating...");

            Configuration defaultConfig = GetDefaultConfig();

            if (string.Compare(_config.Version, "1.0.0") < 0)
                _config = defaultConfig;

            if (string.Compare(_config.Version, "1.0.3") < 0)
                _config.BlockSeedsFrom = defaultConfig.BlockSeedsFrom;

            if (string.Compare(_config.Version, "1.0.5") < 0)
            {
                _config.BlockSeedsFrom = defaultConfig.BlockSeedsFrom;
                _config.BlockSeedsWhenExtracting = defaultConfig.BlockSeedsWhenExtracting;
                _config.BlockSeedsWhenPicking = defaultConfig.BlockSeedsWhenPicking;
            }

            PrintWarning("Config update complete! Updated from version " + _config.Version + " to " + Version.ToString());
            _config.Version = Version.ToString();
        }

        private Configuration GetDefaultConfig()
        {
            return new Configuration
            {
                Version = Version.ToString(),
                BlockSeedsFrom = new List<string>
                {
                    "pumpkin",
                    "corn",
                    "potato",
                    "black.berry",
                    "blue.berry",
                    "green.berry",
                    "white.berry",
                    "yellow.berry",
                    "red.berry"
                },
                BlockSeedsWhenExtracting = true,
                BlockSeedsWhenPicking = true
            };
        }

        #endregion Configuration

        #region Oxide Hooks

        private void Init()
        {
            _plugin = this;
        }

        private void Unload()
        {
            if (_playersConsuming != null)
                _playersConsuming.Clear();

            if (_consumingPositions != null)
                _consumingPositions.Clear();

            _config = null;
            _plugin = null;
        }

        private object OnItemAction(Item item, string action, BasePlayer player)
        {
            if (player == null || item == null)
                return null;

            if (action == "consume")
            {
                if (_config.BlockSeedsFrom.Contains(item.info.shortname))
                    MarkConsuming(player);

                return null;
            }

            if (action == "extract" && _config.BlockSeedsWhenExtracting &&_config.BlockSeedsFrom.Contains(item.info.shortname))
            {
                SendReplyLocalized(player, Lang.Info_SeedExtractionBlocked);
                return true;
            }

            return null;
        }

        private object OnCollectiblePickup(CollectibleEntity collectible, BasePlayer player, bool eat)
        {
            if (collectible == null || collectible.itemList == null)
                return null;

            if (eat && player != null)
            {
                foreach (ItemAmount itemAmount in collectible.itemList)
                {
                    if (itemAmount.itemDef != null && _config.BlockSeedsFrom.Contains(itemAmount.itemDef.shortname))
                    {
                        MarkConsuming(player);
                        break;
                    }
                }
            }

            if (_config.BlockSeedsWhenPicking)
                collectible.itemList = System.Array.FindAll(collectible.itemList, itemAmount => !IsBlockedSeed(itemAmount.itemDef));

            return null;
        }

        private void OnGrowableGather(GrowableEntity growable, BasePlayer player, bool eat)
        {
            if (!eat || growable == null || player == null || growable.Properties == null)
                return;

            ItemDefinition fruit = growable.Properties.pickupItem;
            if (fruit != null && _config.BlockSeedsFrom.Contains(fruit.shortname))
                MarkConsuming(player);
        }

        private object OnRandomItemAward(RandomItemDispenser dispenser, RandomItemDispenser.RandomItemChance itemChance, BasePlayer player, Vector3 position)
        {
            if (_config.BlockSeedsWhenPicking && IsBlockedSeed(itemChance.Item))
                return true;

            return null;
        }

        private object CanAcceptItem(ItemContainer container, Item item, int targetPos)
        {
            if (!item.info.shortname.StartsWith("seed."))
                return null;

            BasePlayer player = container.GetOwnerPlayer();
            if (player == null)
                return null;
   
            if (!_playersConsuming.Contains(player.userID))
                return null;

            string foodName = item.info.shortname.Substring(5);
            if (!_config.BlockSeedsFrom.Contains(foodName))
                return null;

            item.Remove();
            return ItemContainer.CanAcceptResult.CannotAccept;
        }

        private void OnEntitySpawned(DroppedItem droppedItem)
        {
            if (droppedItem == null || droppedItem.item == null)
                return;

            if (!droppedItem.item.info.shortname.StartsWith("seed."))
                return;

            string foodName = droppedItem.item.info.shortname.Substring(5);
            if (!_config.BlockSeedsFrom.Contains(foodName))
                return;

            Vector3 seedPosition = droppedItem.transform.position;

            foreach (var kvp in _consumingPositions)
            {
                if (Vector3.Distance(seedPosition, kvp.Value) < 3f)
                {
                    droppedItem.item.Remove();
                    droppedItem.Kill();
                    return;
                }
            }
        }

        #endregion Oxide Hooks

        #region Helpers

        private void MarkConsuming(BasePlayer player)
        {
            ulong userId = player.userID;

            _playersConsuming.Add(userId);
            _consumingPositions[userId] = player.transform.position;

            NextTick(() =>
            {
                _playersConsuming.Remove(userId);
                _consumingPositions.Remove(userId);
            });
        }

        private static bool IsBlockedSeed(ItemDefinition itemDef)
        {
            if (itemDef == null || !itemDef.shortname.StartsWith("seed."))
                return false;

            return _config.BlockSeedsFrom.Contains(itemDef.shortname.Substring(5));
        }

        #endregion Helpers

        #region Localization

        private class Lang
        {
            public const string Info_SeedExtractionBlocked = "Info.SeedExtractionBlocked";
        }

        protected override void LoadDefaultMessages()
        {
            lang.RegisterMessages(new Dictionary<string, string>
            {
                [Lang.Info_SeedExtractionBlocked] = "Extracting seeds from food is disabled on this server.",
            }, this, "en");
        }

        private static string GetLangText(BasePlayer player, string messageKey, params object[] args)
        {
            string userId;
            if (player != null)
                userId = player.UserIDString;
            else
                userId = null;

            string message = _plugin.lang.GetMessage(messageKey, _plugin, userId);

            if (args.Length > 0)
                message = string.Format(message, args);

            return message;
        }

        public static void SendReplyLocalized(BasePlayer player, string messageKey, params object[] args)
        {
            string message = GetLangText(player, messageKey, args);

            if (!string.IsNullOrWhiteSpace(message))
                _plugin.SendReply(player, message);
        }

        #endregion Localization
    }
}