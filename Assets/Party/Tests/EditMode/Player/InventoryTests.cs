using System.Collections.Generic;
using Alarma.Player.Items;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Alarma.Player.Tests
{
    // Barra rápida de 5 espacios libres, mochila, arrastre y selección.
    public sealed class InventoryTests
    {
        private readonly List<ScriptableObject> created = new List<ScriptableObject>();
        private ItemDefinition pistol, crowbar, lockpick, zipTies;

        [SetUp]
        public void SetUp()
        {
            pistol = Item("pistola", ItemCategory.Weapon, 1);
            crowbar = Item("palanca", ItemCategory.Tool, 1);
            lockpick = Item("ganzua", ItemCategory.Tool, 1);
            zipTies = Item("bridas", ItemCategory.Consumable, 10);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in created) Object.DestroyImmediate(asset);
            created.Clear();
        }

        [Test]
        public void AnyItemFitsAnyHotbarSlot()
        {
            var inventory = Create();
            inventory.Add(pistol, 1);
            Assert.IsTrue(inventory.Equip(0, 1), "Los espacios de la barra son libres.");
            Assert.AreEqual(pistol, inventory.Hotbar(1).Item);
        }

        [Test]
        public void DraggingBetweenHotbarSlotsSwapsAndKeepsTheHand()
        {
            var inventory = Create();
            inventory.Add(pistol, 1); inventory.Add(crowbar, 1);
            inventory.Equip(0, 0); inventory.Equip(inventory.FindInBackpack(crowbar), 1);
            inventory.Select(0);
            Assert.IsTrue(inventory.Move(true, 0, true, 1));
            Assert.AreEqual(crowbar, inventory.Hotbar(0).Item);
            Assert.AreEqual(pistol, inventory.Hotbar(1).Item);
            Assert.AreEqual(1, inventory.Selected, "La pistola sigue en la mano en su espacio nuevo.");
        }

        [Test]
        public void DraggingFromTheBackpackToTheHotbarAndBack()
        {
            var inventory = Create();
            inventory.Add(lockpick, 1);
            Assert.IsTrue(inventory.Move(false, 0, true, 3));
            Assert.AreEqual(lockpick, inventory.Hotbar(3).Item);
            Assert.IsTrue(inventory.Move(true, 3, false, 7));
            Assert.AreEqual(lockpick, inventory.Backpack(7).Item);
            Assert.IsTrue(inventory.Hotbar(3).IsEmpty);
            Assert.IsFalse(inventory.Move(true, 3, false, 0), "Un espacio vacío no se arrastra.");
        }

        [Test]
        public void EquippingAnOccupiedSlotSwapsWithTheBackpack()
        {
            var inventory = Create();
            inventory.Add(crowbar, 1);
            inventory.Add(lockpick, 1);
            Assert.IsTrue(inventory.Equip(0, 1));
            Assert.IsTrue(inventory.Equip(inventory.FindInBackpack(lockpick), 1));
            Assert.AreEqual(lockpick, inventory.Hotbar(1).Item);
            Assert.GreaterOrEqual(inventory.FindInBackpack(crowbar), 0, "La palanca vuelve a la mochila.");
        }

        [Test]
        public void ConsumablesStackUpToTheirLimit()
        {
            var inventory = Create();
            Assert.AreEqual(0, inventory.Add(zipTies, 14));
            Assert.AreEqual(10, inventory.Backpack(0).Count);
            Assert.AreEqual(4, inventory.Backpack(1).Count);
        }

        [Test]
        public void UnequipReturnsTheItemToTheBackpack()
        {
            var inventory = Create();
            inventory.Add(pistol, 1);
            inventory.Equip(0, 0);
            Assert.IsTrue(inventory.Unequip(0));
            Assert.IsTrue(inventory.Hotbar(0).IsEmpty);
            Assert.AreEqual(pistol, inventory.Backpack(0).Item);
        }

        [Test]
        public void WheelCyclesAroundTheHotbar()
        {
            var inventory = Create();
            var seen = new List<int>();
            inventory.SelectionChanged += seen.Add;
            inventory.Cycle(-1);
            inventory.Cycle(1);
            inventory.Select(2);
            CollectionAssert.AreEqual(new[] { 4, 0, 2 }, seen);
        }

        [Test]
        public void HolsterFreesTheHandsAndTheSameSlotDrawsAgain()
        {
            var inventory = Create();
            inventory.Add(pistol, 1);
            inventory.Equip(0, 0);
            inventory.Holster();
            Assert.IsTrue(inventory.ActiveStack.IsEmpty, "Manos libres al empezar.");
            Assert.AreEqual(pistol, inventory.SelectedStack.Item, "El arma sigue en su espacio.");
            inventory.Select(0);
            Assert.AreEqual(pistol, inventory.ActiveStack.Item, "La tecla del espacio la saca.");
        }

        [Test]
        public void PressingTheSameSlotAgainStowsAndDrawsTheItem()
        {
            var inventory = Create();
            inventory.Add(pistol, 1);
            inventory.Equip(0, 0);
            Assert.AreEqual(pistol, inventory.ActiveStack.Item);
            inventory.Select(0);
            Assert.IsTrue(inventory.Holstered);
            Assert.IsTrue(inventory.ActiveStack.IsEmpty, "Guardada: manos libres.");
            inventory.Select(0);
            Assert.AreEqual(pistol, inventory.ActiveStack.Item);
            inventory.Select(0);
            inventory.Cycle(1);
            Assert.IsFalse(inventory.Holstered, "La rueda saca el objeto del espacio nuevo.");
        }

        [Test]
        public void ConsumingTheLastUnitEmptiesTheSlot()
        {
            var inventory = Create();
            inventory.Add(zipTies, 2);
            inventory.Equip(0, 3);
            inventory.Select(3);
            Assert.IsTrue(inventory.ConsumeActive());
            Assert.AreEqual(1, inventory.ActiveStack.Count);
            Assert.IsTrue(inventory.ConsumeActive());
            Assert.IsTrue(inventory.Hotbar(3).IsEmpty);
            Assert.IsFalse(inventory.ConsumeActive());
        }

        [Test]
        public void ConsumingTheLastUnitRefillsFromTheBackpack()
        {
            var inventory = Create();
            inventory.Add(zipTies, 12); // 10 en una pila y 2 en otra
            inventory.Equip(0, 3);
            inventory.Select(3);
            for (int i = 0; i < 10; i++) Assert.IsTrue(inventory.ConsumeActive());
            Assert.AreEqual(zipTies, inventory.Hotbar(3).Item, "Quedaban bridas en la mochila: el espacio se rellena.");
            Assert.AreEqual(2, inventory.Hotbar(3).Count);
            Assert.AreEqual(-1, inventory.FindInBackpack(zipTies));
        }

        [Test]
        public void EquippingTheSameItemMergesStacks()
        {
            var inventory = Create();
            inventory.Add(zipTies, 13); // 10 + 3
            Assert.IsTrue(inventory.Equip(1, 3)); // las 3 a la barra
            Assert.IsTrue(inventory.Equip(0, 3)); // las 10: completa hasta 10 y quedan 3 en la mochila
            Assert.AreEqual(10, inventory.Hotbar(3).Count);
            Assert.AreEqual(3, inventory.CountOf(zipTies) - inventory.Hotbar(3).Count);
        }

        [Test]
        public void DrawBringsAnItemFromTheBackpackToTheHand()
        {
            var inventory = Create();
            inventory.Add(crowbar, 1);
            inventory.Holster();
            Assert.IsTrue(inventory.Draw(crowbar));
            Assert.AreEqual(crowbar, inventory.ActiveStack.Item, "Queda en la mano, lista para usar.");
            Assert.AreEqual(0, inventory.Selected, "Va al primer espacio libre.");
            Assert.IsFalse(inventory.Draw(pistol), "No lo tiene.");
        }

        [Test]
        public void QuickEquipUsesTheFirstEmptySlot()
        {
            var inventory = Create();
            inventory.Add(crowbar, 1);
            inventory.Add(lockpick, 1);
            Assert.IsTrue(inventory.QuickEquip(0));
            Assert.IsTrue(inventory.QuickEquip(inventory.FindInBackpack(lockpick)));
            Assert.AreEqual(crowbar, inventory.Hotbar(0).Item);
            Assert.AreEqual(lockpick, inventory.Hotbar(1).Item, "La segunda va al siguiente espacio libre.");
        }

        [Test]
        public void WheelSkipsEmptySlots()
        {
            var inventory = Create();
            inventory.Add(pistol, 1);
            inventory.Add(zipTies, 1);
            inventory.Equip(0, 0);
            inventory.Equip(inventory.FindInBackpack(zipTies), 3);
            inventory.Select(0);
            inventory.Cycle(1);
            Assert.AreEqual(3, inventory.Selected, "Salta los espacios vacíos 2 y 3.");
            inventory.Cycle(1);
            Assert.AreEqual(0, inventory.Selected, "Da la vuelta hasta la pistola.");
        }

        private Inventory Create()
        {
            var rules = ScriptableObject.CreateInstance<InventoryRules>();
            created.Add(rules);
            return new Inventory(rules);
        }

        private ItemDefinition Item(string id, ItemCategory category, int stack)
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.Configure(id, id, "", category, ItemTier.Starter, stack, null, null, HoldStyle.Pistol);
            created.Add(item);
            return item;
        }
    }
}
