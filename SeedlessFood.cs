/*
 * Copyright (C) 2024 Game4Freak.io
 * This mod is provided under the Game4Freak EULA.
 * Full legal terms can be found at https://game4freak.io/eula/
 */

using Newtonsoft.Json;
using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Seedless Food", "VisEntities", "1.0.3")]
    [Description("Prevents seeds from being produced when players eat fruits or vegetables.")]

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

            [JsonProperty("Block Seeds From (shortnames)")]
            public List<string> BlockSeedsFrom { get; set; }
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
                }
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

        private void OnItemAction(Item item, string action, BasePlayer player)
        {
            if (player == null || item == null)
                return;

            if (action == "consume")
            {
                if (_config.BlockSeedsFrom.Contains(item.info.shortname))
                {
                    _playersConsuming.Add(player.userID);
                    _consumingPositions[player.userID] = player.transform.position;

                    NextTick(() =>
                    {
                        _playersConsuming.Remove(player.userID);
                        _consumingPositions.Remove(player.userID);
                    });
                }
            }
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
    }
}