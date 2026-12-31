using System.Collections.Generic;
using System.Linq;
using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.CraftFromChests.SelfTest
{
    /// <summary>What the test could not set up, as opposed to a wrong result of the mod.</summary>
    internal sealed class TestSetupException : System.Exception
    {
        public TestSetupException(string message) : base(message) { }
    }

    /// <summary>
    /// The temporary chests, the only ones the mod sees during the test (<see cref="ChestSearch.Only"/>), what the other
    /// player does to them, and the check of the totals. <see cref="Dispose"/> removes everything and gives the player's
    /// inventory back. The chests are never saved with the world (<c>ZDO.Persistent</c>).
    /// </summary>
    internal sealed class TestBench
    {
        public const int ChestCount = 3;
        private const string ChestPrefab = "piece_chest_wood";
        private const float Height = 4f;
        /// <summary>Owner of a chest held by "the other player": nobody has this id, requests to it go nowhere.</summary>
        private const long Stranger = 1L;

        public readonly Player Player;
        public readonly TestItems Items;
        public readonly List<Container> Chests = new List<Container>();
        private readonly List<string> m_inventoryBefore;
        private readonly EffectList m_moveEffects;

        public Container Chest => Chests[0];
        public string Ingredient => TestItems.Name(Items.Ingredient);
        private string Product => TestItems.Name(Items.Product);

        public TestBench(Player player, TestItems items)
        {
            Player = player;
            Items = items;
            m_inventoryBefore = Describe(player.m_inventory);
            m_moveEffects = InventoryGui.instance.m_moveItemEffects;
            InventoryGui.instance.m_moveItemEffects = new EffectList();  // hundreds of transfers: no sound
        }

        /// <summary>Creates the chests. Apart from the constructor: a failure half-way still leaves something to dispose of.</summary>
        public void Build()
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(ChestPrefab);
            if (prefab == null) throw new TestSetupException($"no {ChestPrefab} prefab");
            ChestSearch.Only = Chests;
            for (int i = 0; i < ChestCount; i++)
            {
                Vector3 position = Player.transform.position + Vector3.up * (Height + i) + Player.transform.right * i;
                Chests.Add(Create(prefab, position));
            }
            NearbyChests.ForgetList();
            if (NearbyChests.Find(Player.transform.position).Count != ChestCount)
                throw new TestSetupException("temporary chests not usable here (someone's ward?), try elsewhere");
        }

        private Container Create(GameObject prefab, Vector3 position)
        {
            GameObject go = Object.Instantiate(prefab, position, Quaternion.identity);
            var chest = go.GetComponent<Container>();
            ZDO zdo = chest.m_nview.GetZDO();
            zdo.Persistent = false;
            zdo.Set(ZDOVars.s_creator, Player.GetPlayerID());
            chest.m_piece.m_creator = Player.GetPlayerID();
            chest.m_openEffects = new EffectList();
            chest.m_closeEffects = new EffectList();
            Object.Destroy(go.GetComponent<WearNTear>());  // nothing holds it up: it would collapse
            return chest;
        }

        // ---- The two players

        /// <summary>Chests of the start of a round, seen by a search like in normal play.</summary>
        public void Start(params int[] amounts)
        {
            for (int i = 0; i < Chests.Count; i++)
            {
                Inventory inventory = Chests[i].m_inventory;
                inventory.RemoveAll();
                int amount = i < amounts.Length ? amounts[i] : 0;
                if (amount > 0) inventory.AddItem(TestItems.New(Items.Ingredient, amount));
            }
            NearbyChests.Find(Player.transform.position);
            ExpectTotals(amounts.Sum(), 0, 0);
        }

        /// <summary>
        /// The other player's version of the chest arrives, as in <c>ZDOMan.RPC_ZDOData</c>: other stored items, higher
        /// data revision, and the copy in memory still the old one.
        /// </summary>
        public void Receive(Container chest, System.Action<Inventory> change)
        {
            ZDO zdo = chest.m_nview.GetZDO();
            int copy = chest.m_inventory.CountItems(Ingredient);
            Inventory hers = Stored(chest);
            change(hers);
            var package = new ZPackage();
            hers.Save(package);
            ZDOExtraData.Set(zdo.m_uid, ZDOVars.s_items, package.GetArray());
            zdo.DataRevision += 1;
            if (chest.m_inventory.CountItems(Ingredient) != copy || zdo.DataRevision == chest.m_lastRevision)
                throw new TestSetupException("the imitated change was applied at once");
        }

        /// <summary>She stored (positive) or took (negative) some of the ingredient.</summary>
        public void Receive(Container chest, int delta) => Receive(chest, hers =>
        {
            if (delta > 0) hers.AddItem(TestItems.New(Items.Ingredient, delta));
            else hers.RemoveItem(Ingredient, -delta);
        });

        /// <summary>What one chest can hold of the ingredient.</summary>
        public int Capacity => Chest.m_width * Chest.m_height * StackSize;

        private int StackSize => Items.Ingredient.m_itemData.m_shared.m_maxStackSize;

        /// <summary>She fills the chest with the ingredient, up to <paramref name="room"/> less than it can hold.</summary>
        public void FillUp(Container chest, int room) => Receive(chest, hers =>
        {
            hers.RemoveAll();
            for (int left = Capacity - room; left > 0; left -= StackSize)
                hers.AddItem(TestItems.New(Items.Ingredient, Mathf.Min(StackSize, left)));
        });

        public void GiveToStranger(Container chest) => chest.m_nview.GetZDO().SetOwner(Stranger);

        public void GiveBack(Container chest) => chest.m_nview.GetZDO().SetOwner(ZDOMan.GetSessionID());

        public ItemDrop.ItemData GiveToPlayer(int amount)
        {
            ItemDrop.ItemData item = TestItems.New(Items.Ingredient, amount);
            if (!Player.m_inventory.AddItem(item)) throw new TestSetupException("no room in the inventory");
            return item;
        }

        /// <summary>Takes back whatever the test put in the inventory; the player had none of these two items.</summary>
        public void ClearPlayer()
        {
            Inventory inventory = Player.m_inventory;
            if (inventory.m_inventory.RemoveAll(i => i.m_shared.m_name == Ingredient || i.m_shared.m_name == Product) > 0)
                inventory.Changed();
        }

        // ---- Checks

        /// <summary>The items as stored for everyone, not the copy in memory.</summary>
        private static Inventory Stored(Container chest)
        {
            var inventory = new Inventory(chest.m_name, null, chest.m_width, chest.m_height);
            byte[] items = StoredBytes(chest);
            if (items != null) inventory.Load(new ZPackage(items));
            return inventory;
        }

        public static byte[] StoredBytes(Container chest) => chest.m_nview.GetZDO().GetByteArray(ZDOVars.s_items);

        /// <summary>Exact amounts: ingredient in all the chests together and on the player, product on the player.</summary>
        public void ExpectTotals(int inChests, int onPlayer, int product)
        {
            int stored = 0;
            foreach (Container chest in Chests)
            {
                int amount = Stored(chest).CountItems(Ingredient);
                int copy = chest.m_inventory.CountItems(Ingredient);
                if (copy != amount) throw new TestFailure($"chest shows {copy} but {amount} are stored");
                stored += amount;
            }
            int held = Player.m_inventory.CountItems(Ingredient), made = Player.m_inventory.CountItems(Product);
            if (stored == inChests && held == onPlayer && made == product) return;
            throw new TestFailure($"chests {stored} (expected {inChests}), player {held} ({onPlayer}), crafted {made} ({product})",
                stored + held - inChests - onPlayer);
        }

        // ---- End

        /// <summary>Removes the chests and the test items; false if the player's inventory is not as it was. Safe to call at any point.</summary>
        public bool Dispose()
        {
            // First what would hinder normal play if the rest failed
            ChestContent.Bypassed = false;
            ChestSearch.Only = null;
            NearbyChests.ForgetList();
            if (InventoryGui.instance != null) InventoryGui.instance.m_moveItemEffects = m_moveEffects;
            foreach (Container chest in Chests)
            {
                if (chest == null || chest.m_nview.GetZDO() == null || ZNetScene.instance == null) continue;
                GiveBack(chest);  // only its owner can delete it
                ZNetScene.instance.Destroy(chest.gameObject);
            }
            Chests.Clear();
            if (Player == null) return false;
            ClearPlayer();
            return Describe(Player.m_inventory).SequenceEqual(m_inventoryBefore);
        }

        private static List<string> Describe(Inventory inventory) => inventory.GetAllItems()
            .Select(i => $"{i.m_gridPos.x},{i.m_gridPos.y} {i.m_shared.m_name} {i.m_quality} {i.m_stack} {i.m_worldLevel} {i.m_equipped}")
            .OrderBy(text => text, System.StringComparer.Ordinal).ToList();
    }
}
