# Entrega 1 — Vender, dinero de la banda y tienda de la guarida: plan

> **Para quien ejecuta:** sub-skill requerida: superpowers:executing-plans (o subagent-driven-development). Pasos con casillas `- [ ]`.

**Objetivo:** cerrar el ciclo robar → vender → comprar: el botín recuerda su local, el reducidor lo convierte en dinero de la banda (con bono si fue limpio), la tienda de la guarida vende equipo por niveles y el progreso se guarda.

**Arquitectura:** lógica pura en C# (cuenta, pago, desbloqueos, compra, registro del botín) probada en EditMode; componentes delgados en escena que la usan; datos en ScriptableObjects; comunicación por interfaces de `Core/Contracts` y eventos. Todo local; cada componente que decide (cuenta, venta, compra) será del host en Task 02.

**Tecnología:** Unity 6000.3.27f2, C#, NUnit (Test Runner EditMode), UGUI para la pantalla de tienda (como `InventoryScreen`).

**Diseño:** `Assets/Party/docs/2026-12-08-atracos-por-etapas-design.md` (sección «Entrega 1»).

## Restricciones globales

- Todo en `Assets/Party`. Namespaces `Alarma.Economy`, `Alarma.Heist`, `Alarma.UI`, `Alarma.Core`.
- SOLID, eventos, sin `FindObjectOfType`, sin singletons; comentarios breves en español, nombres en inglés; sin código muerto.
- Bono por golpe limpio: minimarket y demás locales chicos **+25 %**, supermercado **+30 %**, joyería **+40 %**, banco **+60 %**.
- Niveles: Inicial desde el inicio; Medio al **vender** botín de cualquier local; Avanzado al vender botín de **joyería o banco**.
- Catálogo inicial: palanca, ganzúa, bridas, munición de pistola. Medio: escopeta, táser, taladro, cortavidrios, hackeo, humo. Avanzado: rifle, termita, gancho, aturdidora, EMP.
- Fianza (`LootSettings.Bail`, 500) sale del dinero de la banda; si no alcanza, se paga lo que haya (sin deuda). Al arresto se pierde el botín de la bolsa; el equipo se conserva.
- El reducidor no compra con estrellas de búsqueda activas («Piérdele el rastro a la policía primero»). Decisión mía, coherente con «golpe con huida» del GDD.
- Guardado en archivo local (`Application.persistentDataPath/alarma_banda.json`) detrás de una interfaz; Cloud Save en Task 31.
- Commit **solo** tras la prueba y confirmación de Alain, uno solo: `task-29-30: reducidor, dinero de la banda y tienda de la guarida` con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Sin FBX de Mixamo, `Generated/` ni carpetas `~`.
- Cambios de constructor: subir `City25Builder.Version` y que Alain ejecute «Crear y probar juego».
- Compilar fuera de Unity con el `dotnet build` habitual (0 errores) antes de pasar a Unity.

## Foco de revisión

1. Vender dos veces la misma bolsa (doble E rápida): el segundo intento no paga nada.
2. Botín de dos locales en la misma bolsa, uno limpio y otro con alarma: el bono solo aplica al limpio.
3. Lanzar la bolsa (G) y recogerla: el botín conserva su origen y su estado limpio/sucio.
4. El local se repone (`ShopRestock`) antes de vender: el botín ya robado no pierde su estado.
5. Archivo de guardado ausente o corrupto: el juego arranca con la partida nueva, sin excepción.

---

### Task 1: Cuenta, pago y desbloqueos (lógica pura)

**Archivos:**
- Crear: `Scripts/Core/Contracts/IBandAccount.cs`
- Crear: `Scripts/Economy/BandAccount.cs`, `Scripts/Economy/HeistPayout.cs`, `Scripts/Economy/UnlockProgress.cs`, `Scripts/Economy/EconomySettings.cs`
- Modificar: `Scripts/Economy/Alarma.Economy.asmdef` (referencias: `Alarma.Core`, `Alarma.Player`, `Alarma.Heist`)
- Crear: `Tests/EditMode/Economy/Alarma.Economy.EditModeTests.asmdef` (refs `Alarma.Core`, `Alarma.Economy`, `Alarma.Player`, `Alarma.Heist`; `TestAssemblies`), `Tests/EditMode/Economy/EconomyTests.cs`

**Interfaces:**
- Produce:
  - `interface IBandAccount { int Balance { get; } event Action<int> Changed; void Deposit(int amount); bool TrySpend(int amount); int PayUpTo(int amount); }` (Core).
  - `sealed class BandAccount : IBandAccount` con `BandAccount(int start = 0)`.
  - `readonly struct LootLot { string PlaceKind; int Amount; bool Clean; }` — vive en `Alarma.Heist` (Task 2), aquí solo se consume.
  - `EconomySettings : ScriptableObject` con `float BonusFor(string placeKind)` (tabla kind→bono; por defecto 0,25) y `ItemTier TierUnlockedBy(string placeKind)` (joyería/banco → Advanced; otros → Mid).
  - `static class HeistPayout { int Total(IEnumerable<LootLot> lots, EconomySettings s); }` — suma `Amount` y agrega `Amount * BonusFor(kind)` redondeado hacia abajo solo a los lotes limpios.
  - `sealed class UnlockProgress { ItemTier Highest { get; } bool Allows(ItemTier t); void Unlock(ItemTier t); event Action Changed; }` (nunca baja).

- [ ] **Step 1: pruebas que fallan** en `EconomyTests.cs`:
  - `DepositAndSpend`: `Deposit(1000)`; `TrySpend(600)` true, Balance 400; `TrySpend(500)` false, Balance 400.
  - `PayUpToNeverGoesNegative`: Balance 300; `PayUpTo(500)` devuelve 300, Balance 0.
  - `NegativeAmountsIgnored`: `Deposit(-5)` y `TrySpend(-5)` no cambian Balance.
  - `CleanBonusOnlyOnCleanLots`: lotes `(joyeria, 1000, limpio)` y `(minimarket, 400, sucio)` → `Total` = 1000 + 400 + 400 = 1800.
  - `BonusTable`: minimarket .25, supermercado .30, joyeria .40, banco .60, `comida` .25.
  - `UnlockNeverLowers`: Unlock(Advanced) y luego Unlock(Mid) → Highest Advanced; `Allows(Starter)` y `Allows(Mid)` true.
- [ ] **Step 2: compilar** (`dotnet build` del proyecto de pruebas) — falla por tipos inexistentes.
- [ ] **Step 3: implementar** los tipos de arriba.
- [ ] **Step 4: compilar** 0 errores y correr en Unity (Window › General › Test Runner › EditMode › `EconomyTests`): todo verde.

### Task 2: El botín recuerda su local y si fue limpio

**Archivos:**
- Crear: `Scripts/Heist/Loot/LootLot.cs`, `Scripts/Heist/Loot/LootLedger.cs`, `Scripts/Heist/HeistPlace.cs`
- Modificar: `Scripts/Heist/Loot/LootBag.cs`, `CashRegister.cs`, `DisplayCase.cs`, `Safe.cs`, `DroppedLootBag.cs`, `ShopRestock.cs`
- Test: `Tests/EditMode/Economy/LootLedgerTests.cs`

**Interfaces:**
- Produce:
  - `readonly struct LootLot(string placeKind, int amount, bool clean)`.
  - `HeistPlace : MonoBehaviour` en la raíz de cada local robable: `string Kind`; `void Configure(string kind, ShopAlert alert)`; `int Heist { get; }` (sube con cada reposición); `bool WasAlarmed(int heist)`; escucha `ShopAlert.Level` ≥ `AlertLevel.Alarm` y marca el golpe actual; `void BeginNextHeist()` lo llama `ShopRestock` al reponer.
  - `sealed class LootLedger`: `void Add(HeistPlace place, int amount)`; `void AddLots(IEnumerable<LootLot>)`; `IReadOnlyList<LootLot> Snapshot()` (resuelve `Clean = !place.WasAlarmed(heist del momento del robo)`); `int Value`; `IReadOnlyList<LootLot> TakeAll()` (vacía); `void Clear()`.
  - `LootBag`: `Add(int amount, HeistPlace origin)` reemplaza a `Add(int)`; `IReadOnlyList<LootLot> TakeAll()` (para el reducidor, deja 0 y avisa `Changed`); `void Confiscate()` (deja 0). `Throw`/`PickUp` pasan los lotes a `DroppedLootBag` y de vuelta. `PayBail` se elimina (la fianza pasa a la cuenta, Task 5).
  - Para pruebas sin escena, `LootLedger` acepta un `Func<bool>` de «¿hubo alarma?» por lote (el `HeistPlace` lo provee).
- [ ] **Step 1: pruebas que fallan** (`LootLedgerTests`): `KeepsOriginPerLot`; `AlarmAfterRobberyMakesLotDirty` (alarma después del robo y antes de vender → sucio); `RestockDoesNotCleanOldLoot` (alarma en golpe 0, reposición, venta → sigue sucio); `TakeAllEmpties` (segundo `TakeAll` vacío, Foco 1); `ThrowAndPickUpKeepsLots` (`TakeAll` + `AddLots` conserva origen y estado, Foco 3).
- [ ] **Step 2: compilar**: falla.
- [ ] **Step 3: implementar**; actualizar las tres fuentes para pasar `GetComponentInParent<HeistPlace>()`; sin `HeistPlace` (null) el lote cuenta como local chico y limpio.
- [ ] **Step 4: compilar** 0 errores y Test Runner verde (incluye `InventoryTests` y `AlertMachineTests` existentes).

### Task 3: Reducidor

**Archivos:**
- Crear: `Scripts/Economy/Fence.cs`
- Test: `Tests/EditMode/Economy/EconomyTests.cs` (agregar)

**Interfaces:**
- Consume: `IBandAccount`, `HeistPayout`, `UnlockProgress`, `EconomySettings`, `LootBag.TakeAll`, `WantedLevelChannel.Stars`.
- Produce: `Fence : MonoBehaviour, IInteractable`; `Configure(IBandAccount account, UnlockProgress unlocks, EconomySettings settings, WantedLevelChannel wanted)`; `event Action<int, int> Sold` (total, bono). `static int Sell(IEnumerable<LootLot> lots, IBandAccount account, UnlockProgress unlocks, EconomySettings s)` hace la venta pura (deposita, desbloquea por cada `PlaceKind`, devuelve total).
- Textos: `PromptFor` → «Vender botín ($X)» con botín; vacío sin botín. `CanInteract` false con estrellas > 0 y el texto «Piérdele el rastro a la policía primero». `Interact` → «Vendido: $X (bono golpe limpio $Y)». `InteractionDuration` 1,5 s.
- [ ] **Step 1: pruebas que fallan**: `SellDepositsAndUnlocks` (lote joyería limpio 1000 → cuenta 1400, `Highest` Advanced); `SellSmallShopUnlocksMid`; `SellNothingPaysZero`.
- [ ] **Step 2–4:** compilar (falla), implementar, compilar y Test Runner verde.

### Task 4: Catálogo, compra y pantalla de tienda

**Archivos:**
- Crear: `Scripts/Economy/StoreCatalog.cs`, `Scripts/Economy/StorePurchase.cs`, `Scripts/Economy/StoreTerminal.cs`, `Scripts/UI/Store/StoreScreen.cs`
- Modificar: `Scripts/Player/Items/Actions/AmmoPouch.cs` (agregar `void AddReserve(ItemDefinition item, IMagazine gun, int rounds)`), `Scripts/UI/Alarma.UI.asmdef` (+`Alarma.Economy`)
- Test: `Tests/EditMode/Economy/StoreTests.cs`

**Interfaces:**
- Produce:
  - `StoreCatalog : ScriptableObject` con `IReadOnlyList<StoreEntry> Entries`; `[Serializable] class StoreEntry { ItemDefinition Item; int Count; int Price; ItemTier Tier; bool Ammo; }` (Ammo: suma `Count` balas de reserva al arma `Item` en vez de darla).
  - `enum PurchaseResult { Bought, Locked, NotEnoughMoney, NoRoom }`.
  - `static class StorePurchase { PurchaseResult TryBuy(StoreEntry e, IBandAccount a, UnlockProgress u, Inventory inv, Action<StoreEntry> giveAmmo); }` — revisa nivel, luego dinero, luego espacio (`Inventory.Add` devuelve lo que no entró; si no entra nada, `NoRoom` y no cobra).
  - `StoreTerminal : MonoBehaviour, IInteractable` (texto «Tienda de la banda», 0 s) → `event Action Opened`.
  - `StoreScreen` (UGUI, mismo estilo que `InventoryScreen`): lista por nivel con ícono, nombre, precio; candado y «Se desbloquea al robar …» si `!Allows`; botón Comprar; muestra el dinero de la banda; Esc o E cierra; bloquea el control del jugador mientras está abierta (como el inventario).
- [ ] **Step 1: pruebas que fallan** (`StoreTests`): `LockedTierRefuses` (Mid sin desbloquear → Locked, sin cobrar); `NotEnoughMoneyRefuses`; `BuyChargesAndGives` (palanca $300 con $500 → Bought, Balance 200, inventario la contiene); `NoRoomDoesNotCharge`.
- [ ] **Step 2–4:** compilar (falla), implementar, compilar y Test Runner verde.

### Task 5: Guardado, fianza, dinero en pantalla y nueva partida

**Archivos:**
- Crear: `Scripts/Core/Contracts/IProgressStore.cs`, `Scripts/Economy/BandProgress.cs` (datos serializables), `Scripts/Economy/JsonFileProgressStore.cs`, `Scripts/Economy/BandEconomy.cs`, `Scripts/UI/Hud/BandMoneyView.cs`
- Modificar: `Scripts/City/PlaytestR7/ReviewPlayerLife.cs` (`Imprison`: `loot.Confiscate()` y la fianza con `IBandAccount.PayUpTo(Bail)`), `Scripts/UI/Pause/PauseMenuScreen.cs` (botón «Nueva partida» con confirmación → `event Action NewGameRequested`), `Scripts/UI/Hud/HudLayout.cs` (lugar del dinero de la banda bajo el botín)
- Test: `Tests/EditMode/Economy/ProgressStoreTests.cs`

**Interfaces:**
- Produce:
  - `interface IProgressStore { bool TryLoad(out string json); void Save(string json); void Delete(); }` (Core; cadena JSON para no acoplar Core a Economy).
  - `[Serializable] class BandProgress { int money; int tier; List<string> items; List<int> counts; }` (equipo del inventario al guardar).
  - `BandEconomy : MonoBehaviour`: crea y expone `IBandAccount Account`, `UnlockProgress Unlocks`; `Configure(IProgressStore store, Func<string, ItemDefinition> findItem)` donde `findItem` resuelve `Id` → `ItemDefinition` (el constructor lo arma con los ítems de `ItemAssets`); carga en `Awake`; `SaveNow()`; `ResetProgress()`. Guarda tras cada venta y compra, y cuando el jugador entra a la guarida: `HideoutSaveZone` (nuevo, `Scripts/Economy/HideoutSaveZone.cs`, trigger que cubre el interior de la guarida y llama `SaveNow()` al entrar el jugador, capa 30).
  - `BandMoneyView`: «BANDA $X» con conteo al cambiar, debajo de `LootView`.
- [ ] **Step 1: pruebas que fallan** (`ProgressStoreTests`, con un `IProgressStore` en memoria): `RoundTrip` (dinero 1234, nivel Mid y 2 ítems vuelven iguales); `MissingSaveStartsFresh` (TryLoad false → dinero 0, Starter); `CorruptSaveStartsFresh` («{no json» → partida nueva, sin excepción; Foco 5).
- [ ] **Step 2–4:** compilar (falla), implementar, compilar y Test Runner verde.

### Task 6: Armado en la ciudad y prueba en vivo

**Archivos:**
- Crear: `Scripts/City/Editor/City25/City25Economy.cs`, assets `Data/Economy/Economia.asset` (EconomySettings) y `Data/Economy/CatalogoTienda.asset` (StoreCatalog)
- Modificar: `Scripts/City/Editor/City25/City25Loot.cs` (agregar `HeistPlace` con `data.place.kind` y su `ShopAlert` en cada local con botín), `Scripts/City/Editor/City25/City25Builder.cs` (llamar `City25Economy.Place`, versión siguiente), `Scripts/City/Editor/PlaytestR7/ReviewPlayerRig.cs` (crear `BandEconomy`, `BandMoneyView`, `StoreScreen`; conectar fianza y pausa)

**Interfaces:**
- Consume: todo lo anterior.
- `City25Economy.Place(world, hideoutModel, output)`:
  - `StoreTerminal` sobre la malla `Board` del tablero «EL GOLPE» de la guarida (trigger delante del tablero).
  - Reducidor: un civil del elenco (reusar la creación de personal de `CityHeistCast`) parado en una esquina o callejón a 40–80 m de la entrada de la guarida, sobre vereda, con `Fence`. Si no hay sitio válido, el constructor se detiene con un mensaje claro.
  - `HideoutSaveZone` con un `BoxCollider` trigger del tamaño del interior de la guarida.
  - Precios de partida en `CatalogoTienda.asset`: palanca 300, ganzúa 250, bridas ×5 150, munición de pistola ×10 100; escopeta 2500, táser 1200, taladro 1800, cortavidrios 900, hackeo 2000, humo 400; rifle 6000, termita 3500, gancho 2500, aturdidora 800, EMP 3000.
- [ ] **Step 1:** compilar 0 errores; Test Runner EditMode todo verde.
- [ ] **Step 2:** «Crear y probar juego»; `Editor.log` sin excepciones del juego tras «Alarma: jugando».
- [ ] **Step 3: prueba en vivo** (computer-use): robar una caja sin alarma → ir al reducidor → vender (dinero y bono en pantalla, desbloquea Medio) → guarida → tienda: comprar palanca y ver el candado de Avanzado → salir de Play y volver: dinero y palanca siguen → robar con alarma, vender tras perder estrellas: sin bono → dejarse arrestar con botín: botín perdido, fianza descontada.
- [ ] **Step 4:** actualizar `TASKS.md` (entrega 1 de atracos por etapas) y entregar a Alain: archivos, pasos para el editor, cómo probarlo y explicación para aprender. Esperar su confirmación antes del commit.
