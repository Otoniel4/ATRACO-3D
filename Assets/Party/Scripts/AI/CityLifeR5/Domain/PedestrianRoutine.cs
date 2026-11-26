using System;
namespace Alarma.AI.CityLife
{
    public readonly struct CityPoint
    {
        public readonly float X,Y,Z;
        public CityPoint(float x,float y,float z){X=x;Y=y;Z=z;}
    }
    public interface IPedestrianMotor {bool MoveTo(CityPoint destination);bool HasArrived{get;}void Stop();}
    public enum PedestrianState {Inactive,Walking,WaitingForEntry,Entering,Browsing,PickingUp,WaitingForSpace,Queueing,Placing,Scanning,Paying,ReceivingReceipt,Collecting,ClearingCounter,Leaving,Resting,Failed,Completed,ApproachingCounter,UsingService,ApproachingBarter,Bartering,InspectingGarment,ApproachingFittingRoom,TryingOn,LeavingFittingRoom,WalkingToTable,ServingMeal,SittingDown,Eating,StandingUp,WaitingForMeal,WalkingToPickup,WaitingAtTable}
    public sealed class PedestrianPlan
    {
        public CityPoint[] Walk=Array.Empty<CityPoint>(),Entry=Array.Empty<CityPoint>(),BrowseStations=Array.Empty<CityPoint>(),Exit=Array.Empty<CityPoint>();
        // Puntos de la fila de cada caja (Queues[caja][lugar]); el primero está junto al mostrador.
        public CityPoint[][] Queues=Array.Empty<CityPoint[]>();
        public CityPoint[] Counters=Array.Empty<CityPoint>();
        public float BrowseSeconds=1.5f,RestSeconds=3f,TravelTimeout=80f,QueueTimeout=80f;
        public float ServiceSeconds;
        public bool RequiresServiceContact;
        public bool Barter;
        public CounterTiming Timing=CounterTiming.Standard;
        // Puestos que mira antes del suyo y si al final compra: no todos los clientes se llevan algo.
        public int[] Looks=Array.Empty<int>();
        public bool Buys=true;
        internal FittingRoomReservations FittingRooms;
        internal DiningReservations Dining;
        internal float MealSeconds;
        internal bool KitchenRequired;
        internal CityPoint? CoffeePickup, FoodPickup;
        internal CityPoint[] MealWaiting = Array.Empty<CityPoint>();
        internal int[] TableServiceSeats = Array.Empty<int>();
        internal int MenuItem;
        internal int GarmentStations;
        internal int PreferredStation = -1;
        internal int FirstUpperStation = -1, FirstUpperCheckout;
        internal float InspectSeconds = 1.65f, FittingSeconds = 4.2f;
        internal bool TryGarment;
        public int WalletCents=10000;
        public bool VisitsShop=true, OneVisit;
    }

    internal sealed class DiningReservations
    {
        internal const float SitSeconds = 1.35f, StandSeconds = 1.25f;
        private readonly CityPoint[] approaches, counterExits;
        private readonly int?[] owners;
        private readonly int[] tables;
        private readonly System.Collections.Generic.HashSet<int> dirtyTables = new();

        internal DiningReservations(CityPoint[] approaches, CityPoint[] counterExits, int[] tableIds = null)
        {
            this.approaches = approaches;
            this.counterExits = counterExits;
            owners = new int?[approaches.Length];
            tables = tableIds;
        }

        internal CityPoint Approach(int seat) => approaches[seat];
        internal CityPoint CounterExit(int lane) => counterExits[lane];

        // Las plazas están ordenadas por mesa. Completa la mesa en uso antes de abrir la siguiente.
        internal int Reserve(int customer)
        {
            int seat = Array.IndexOf(owners, customer);
            if (seat >= 0) return seat;
            for (int i = 0; i < owners.Length; i++)
            {
                if (!Available(i)) continue;
                owners[i] = customer;
                return i;
            }
            return -1;
        }

        internal int Reserve(int customer, int[] suitable)
        {
            foreach (int seat in suitable)
            {
                if (!Available(seat)) continue;
                owners[seat] = customer;
                return seat;
            }
            return -1;
        }

        internal void Release(int seat, int customer)
        {
            if (seat >= 0 && owners[seat] == customer) owners[seat] = null;
        }

        private bool Available(int seat) => !owners[seat].HasValue && (tables == null || !dirtyTables.Contains(tables[seat]));

        internal void MarkDirty(int table) => dirtyTables.Add(table);
        internal void MarkClean(int table) => dirtyTables.Remove(table);

        internal bool CanClean(int table)
        {
            if (tables == null || !dirtyTables.Contains(table)) return false;
            for (int i = 0; i < tables.Length; i++)
                if (tables[i] == table && owners[i].HasValue) return false;
            return true;
        }
    }

    internal sealed class FittingRoomReservations
    {
        private readonly int?[] owners;
        private readonly CityPoint[] stands, entrances;
        private readonly Action<int, bool> privacyChanged;

        internal FittingRoomReservations(CityPoint[] stands, CityPoint[] entrances, Action<int, bool> privacyChanged)
        {
            this.stands = stands;
            this.entrances = entrances;
            this.privacyChanged = privacyChanged;
            owners = new int?[stands.Length];
        }

        internal CityPoint Stand(int room) => stands[room];
        internal CityPoint Entrance(int room) => entrances[room];

        internal int Reserve(int id)
        {
            int start = (int)((uint)id % (uint)owners.Length);
            for (int offset = 0; offset < owners.Length; offset++)
            {
                int room = (start + offset) % owners.Length;
                if (owners[room].HasValue) continue;
                owners[room] = id;
                return room;
            }
            return -1;
        }

        internal void Privacy(int room, int id, bool closed)
        {
            if (owners[room] == id) privacyChanged(room, closed);
        }

        internal void Release(int room, int id)
        {
            if (owners[room] != id) return;
            owners[room] = null;
            privacyChanged(room, false);
        }
    }
    // Máquina de tareas. Los tiempos de interacción empiezan al llegar, nunca durante el trayecto.
    public sealed class PedestrianRoutine
    {
        private const float LookFraction=.7f, LookPatience=6f;
        private readonly int id;private readonly IPedestrianMotor motor;private readonly CheckoutLanes lanes;private readonly ShopService service;private readonly PedestrianPlan plan;
        private int point,queueIndex=-1,look,lane=-1;private float time;private bool browsing;private ShoppingSession session;
        private bool serviceContact;
        private int fittingRoom = -1;
        internal int DiningSeat { get; private set; } = -1;
        internal bool OrdersFood => plan.Dining != null;
        private void RefundPendingMeal()
        {
            if (!OrdersFood || session?.Stage != ShoppingStage.Paid) return;
            service.CancelUncollected(id);
            plan.WalletCents = session.WalletCents;
        }
        internal bool CoffeeOrder => plan.CoffeePickup.HasValue;
        internal bool HasMealPickup => plan.CoffeePickup.HasValue || plan.FoodPickup.HasValue;
        internal bool MealReady { get; set; }
        internal bool MealFailed { get; set; }
        internal bool TableService { get; private set; }
        internal int MenuItem => plan.MenuItem;
        internal bool AtTable => State is PedestrianState.ServingMeal or PedestrianState.SittingDown or PedestrianState.WaitingAtTable
            or PedestrianState.Eating or PedestrianState.StandingUp;
        internal float SeatProgress => State switch
        {
            PedestrianState.SittingDown => Math.Min(1f, time / DiningReservations.SitSeconds),
            PedestrianState.Eating or PedestrianState.WaitingAtTable => 1f,
            PedestrianState.StandingUp => Math.Max(0f, 1f - time / DiningReservations.StandSeconds),
            _ => 0f
        };
        internal bool MealServed { get; set; }
        internal bool MealUseActive { get; set; }
        internal bool FinishingMeal => time >= plan.MealSeconds - 2.5f;
        public PedestrianState State{get;private set;}=PedestrianState.Inactive;
        public ShoppingSession Session=>session;
        // Caja donde hace fila o paga (-1 antes de elegir).
        public int Lane=>lane;
        internal int FittingRoom => fittingRoom;
        internal float GarmentGestureProgress => Math.Min(1f, time / (State == PedestrianState.TryingOn ? plan.FittingSeconds : plan.InspectSeconds));
        public float StateSeconds=>time;
        public bool ServiceFinishing => State == PedestrianState.UsingService && !WaitingForServiceContact && plan.ServiceSeconds - time <= 6f;
        internal bool WaitingForServiceContact => State == PedestrianState.UsingService && plan.RequiresServiceContact && !serviceContact;
        public CounterTiming Timing=>plan.Timing;
        public bool Carrying=>session!=null && !session.BrowsingOnly && (session.Stage==ShoppingStage.InHand || session.Stage==ShoppingStage.Collected);
        public int WalletCents => plan.WalletCents;
        public bool HoldingBag=>!service.IsWithdrawal && session!=null && !session.BrowsingOnly && session.Stage==ShoppingStage.Collected;
        public bool Interaction=>State>=PedestrianState.Placing && State<=PedestrianState.Collecting || State==PedestrianState.PickingUp;
        // Puesto que está mirando ahora: primero los ajenos de plan.Looks y al final el reservado.
        public int BrowsingStation=>session==null?-1:look<plan.Looks.Length?plan.Looks[look]:session.Station;
        public event Action<PedestrianState> StateChanged;public event Action Purchased;public event Action Failed;
        public PedestrianRoutine(int id,IPedestrianMotor motor,CheckoutLanes lanes,PedestrianPlan plan,ShopService service)
        {this.id=id;this.motor=motor??throw new ArgumentNullException(nameof(motor));this.lanes=lanes??throw new ArgumentNullException(nameof(lanes));this.plan=plan??throw new ArgumentNullException(nameof(plan));this.service=service??throw new ArgumentNullException(nameof(service));}
        public void Start()
        {
            if(plan.Walk.Length==0 || (plan.VisitsShop && (plan.Entry.Length==0 || plan.BrowseStations.Length==0 || !QueuesFit() || plan.Exit.Length==0))){Fail();return;}
            foreach(int station in plan.Looks)if(station<0 || station>=plan.BrowseStations.Length){Fail();return;}
            point=0;Change(PedestrianState.Walking);Move(plan.Walk[0]);
        }
        // Cliente que ya estaba dentro al llegar el jugador: reserva su puesto y empieza mirando ahí.
        // Devuelve el puesto para colocarlo, o -1 si el local está lleno.
        public int BeginInside()
        {
            if(!plan.VisitsShop || plan.Exit.Length==0 || plan.BrowseStations.Length==0 || !QueuesFit()
               || !BeginSession()){session=null;return -1;}
            look=session.BrowsingOnly ? 0 : plan.Looks.Length;point=0;
            Change(PedestrianState.Browsing);
            return session.Station;
        }
        // Una vez colocado en su puesto continúa la visita normal: elige, hace fila, paga y sale.
        public void ResumeInside(){if(State==PedestrianState.Browsing)BrowseNext();}
        public void Tick(float deltaTime)
        {
            if(deltaTime<0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))throw new ArgumentOutOfRangeException(nameof(deltaTime));time+=deltaTime;
            var timing=plan.Timing;
            switch(State)
            {
                case PedestrianState.Walking:
                    if(Timeout() || !motor.HasArrived)break;
                    if(++point<plan.Walk.Length)Move(plan.Walk[point]);else {motor.Stop();Change(plan.VisitsShop?PedestrianState.WaitingForEntry:PedestrianState.Resting);}break;
                case PedestrianState.WaitingForEntry:
                    if(BeginSession()){point=0;Change(PedestrianState.Entering);Move(plan.Entry[0]);}
                    else if(time>(plan.OneVisit ? Math.Min(plan.QueueTimeout, 6f) : plan.QueueTimeout))FinishVisit();break;
                case PedestrianState.Entering:
                    if(Timeout() || !motor.HasArrived)break;
                    if(++point<plan.Entry.Length)Move(plan.Entry[point]);
                    else {look=0;Change(PedestrianState.Browsing);BrowseNext();}break;
                case PedestrianState.Browsing:
                    Browse();break;
                case PedestrianState.UsingService:
                    if (WaitingForServiceContact)
                    {
                        if (time > 8f) BeginExit(direct: true);
                        break;
                    }
                    if (plan.Barter)
                    {
                        if (time > plan.ServiceSeconds + plan.QueueTimeout) BeginExit(direct: true);
                        else if (time >= plan.ServiceSeconds) JoinBarter();
                        break;
                    }
                    if (time >= plan.ServiceSeconds)
                    {
                        if (!service.CompleteService(id)) { Fail(); break; }
                        BeginExit(direct: true);
                    }
                    break;
                case PedestrianState.ApproachingBarter:
                    if (motor.HasArrived) { motor.Stop(); Change(PedestrianState.Bartering); }
                    else if (time > 24f) BeginExit(direct: true);
                    break;
                case PedestrianState.Bartering:
                    if (time > 30f) BeginExit(direct: true);
                    break;
                case PedestrianState.PickingUp:
                    if(time<timing.Pick)break;if(!service.PickUp(id)){Fail();break;}
                    if (plan.FittingRooms != null) { Change(PedestrianState.InspectingGarment); break; }
                    Change(PedestrianState.WaitingForSpace);break;
                case PedestrianState.InspectingGarment:
                    if (time < plan.InspectSeconds) break;
                    if (plan.TryGarment && session.Station < plan.GarmentStations) fittingRoom = plan.FittingRooms.Reserve(id);
                    if (fittingRoom < 0) { Change(PedestrianState.WaitingForSpace); break; }
                    Change(PedestrianState.ApproachingFittingRoom);
                    Move(plan.FittingRooms.Stand(fittingRoom));
                    break;
                case PedestrianState.ApproachingFittingRoom:
                    if (Timeout() || !motor.HasArrived) break;
                    motor.Stop();
                    plan.FittingRooms.Privacy(fittingRoom, id, true);
                    Change(PedestrianState.TryingOn);
                    break;
                case PedestrianState.TryingOn:
                    if (time < plan.FittingSeconds) break;
                    plan.FittingRooms.Privacy(fittingRoom, id, false);
                    Change(PedestrianState.LeavingFittingRoom);
                    Move(plan.FittingRooms.Entrance(fittingRoom));
                    break;
                case PedestrianState.LeavingFittingRoom:
                    if (Timeout() || !motor.HasArrived) break;
                    ReleaseFittingRoom();
                    Change(PedestrianState.WaitingForSpace);
                    break;
                case PedestrianState.WaitingForSpace:
                    int firstUpper = plan.FirstUpperCheckout;
                    int choice = firstUpper <= 0 ? lanes.Choose()
                        : session.Station >= plan.FirstUpperStation ? lanes.Choose(firstUpper, lanes.Count) : lanes.Choose(0, firstUpper);
                    if (choice >= 0 && lanes[choice].TryJoin(id))
                    { lane=choice;queueIndex=-1;Change(PedestrianState.Queueing);UpdateQueue(); }
                    else if(time>plan.QueueTimeout)BeginExit();break;
                case PedestrianState.Queueing:
                    if(time>plan.QueueTimeout){BeginExit();break;}UpdateQueue();
                    if(queueIndex==0 && motor.HasArrived)
                    {
                        if(lane<plan.Counters.Length){Change(PedestrianState.ApproachingCounter);Move(plan.Counters[lane]);}
                        else {motor.Stop();Change(PedestrianState.Placing);}
                    }break;
                case PedestrianState.ApproachingCounter:
                    if(Timeout() || !motor.HasArrived)break;
                    motor.Stop();Change(PedestrianState.Placing);break;
                case PedestrianState.Placing:
                    if(time>=timing.Place){if(service.Place(id))Change(PedestrianState.Scanning);else Fail();}break;
                case PedestrianState.Scanning:
                    if(time>=timing.Scan){if(service.Scan(id))Change(PedestrianState.Paying);else Fail();}break;
                case PedestrianState.Paying:
                    if(time>=timing.Pay){if(service.Pay(id)){if (!service.IsWithdrawal) Purchased?.Invoke();plan.WalletCents=session.WalletCents;if (session.ChangeCents > 0 || service.IsWithdrawal) Change(PedestrianState.ReceivingReceipt); else AfterPayment();}else BeginExit();}break;
                case PedestrianState.ReceivingReceipt:if(time>=timing.Change)AfterPayment();break;
                case PedestrianState.WaitingForMeal:
                    if (MealReady) GoToPickup();
                    else if (MealFailed || time >= 46f) CancelMeal();
                    break;
                case PedestrianState.WalkingToPickup:
                    if (motor.HasArrived) { motor.Stop(); Change(PedestrianState.Collecting); }
                    else if (time > 18f) CancelMeal();
                    break;
                case PedestrianState.Collecting:
                    if (time < timing.Bag) break;
                    bool collected = HasMealPickup ? MealReady && service.CollectPreparedMeal(id) : service.Collect(id);
                    if (!collected) { Fail(); break; }
                    point = 0;
                    if (plan.MealSeconds > 0f) DiningSeat = plan.Dining.Reserve(id);
                    Change(PedestrianState.ClearingCounter);
                    Move(DiningSeat < 0 ? plan.Exit[0] : HasMealPickup ? plan.Dining.Approach(DiningSeat) : plan.Dining.CounterExit(lane));
                    break;
                case PedestrianState.ClearingCounter:
                    if (Timeout() || !motor.HasArrived) break;
                    lanes.Release(id);
                    service.Release(id);
                    if (DiningSeat < 0) { NextExit(); break; }
                    Change(PedestrianState.WalkingToTable);
                    Move(plan.Dining.Approach(DiningSeat));
                    break;
                case PedestrianState.WalkingToTable:
                    if (time > plan.TravelTimeout) { if (TableService) CancelMeal(); else LeaveWithMeal(); break; }
                    if (!motor.HasArrived) break;
                    motor.Stop();
                    MealServed = false;
                    Change(TableService ? PedestrianState.SittingDown : PedestrianState.ServingMeal);
                    break;
                case PedestrianState.SittingDown:
                    if (time >= DiningReservations.SitSeconds) Change(TableService ? PedestrianState.WaitingAtTable : PedestrianState.Eating);
                    break;
                case PedestrianState.WaitingAtTable:
                    if (MealReady && service.CollectPreparedMeal(id))
                    {
                        MealServed = true;
                        Change(PedestrianState.Eating);
                    }
                    else if (MealFailed || time >= 55f)
                    {
                        RefundPendingMeal();
                        Change(PedestrianState.StandingUp);
                    }
                    break;
                case PedestrianState.ServingMeal:
                    if (MealServed) Change(PedestrianState.SittingDown);
                    else if (time >= 4f) LeaveWithMeal();
                    break;
                case PedestrianState.Eating:
                    if (time >= plan.MealSeconds && (!MealUseActive || time >= plan.MealSeconds + 5f))
                        Change(PedestrianState.StandingUp);
                    break;
                case PedestrianState.StandingUp:
                    if (time < DiningReservations.StandSeconds) break;
                    if (MealServed || TableService) BeginExit();
                    else LeaveWithMeal();
                    break;
                case PedestrianState.Leaving:
                    if(!Timeout() && motor.HasArrived)NextExit();break;
                case PedestrianState.Resting:
                    if(time>=plan.RestSeconds){session=null;point=0;Change(PedestrianState.Walking);Move(plan.Walk[0]);}break;
            }
        }
        private void AfterPayment()
        {
            if (plan.MealSeconds > 0f && plan.TableServiceSeats.Length > 0)
            {
                DiningSeat = plan.Dining.Reserve(id, plan.TableServiceSeats);
                if (DiningSeat >= 0)
                {
                    TableService = true;
                    lanes.Release(id);
                    Change(PedestrianState.WalkingToTable);
                    Move(plan.Dining.Approach(DiningSeat));
                    return;
                }
            }
            if (!plan.KitchenRequired || MealReady) { GoToPickup(); return; }
            Change(PedestrianState.WaitingForMeal);
            if (HasMealPickup && plan.MealWaiting.Length > 0)
            {
                Move(plan.MealWaiting[(id - 1) % plan.MealWaiting.Length]);
                lanes.Release(id);
            }
        }

        private void GoToPickup()
        {
            if ((plan.CoffeePickup ?? plan.FoodPickup) is not CityPoint pickup) { Change(PedestrianState.Collecting); return; }
            lanes.Release(id);
            Change(PedestrianState.WalkingToPickup);
            Move(pickup);
        }

        private void CancelMeal()
        {
            RefundPendingMeal();
            BeginExit();
        }
        // Mira los puestos ajenos un rato más corto; si uno está ocupado demasiado tiempo pasa al siguiente.
        // En su puesto decide: toma el producto o se va sin comprar.
        private void Browse()
        {
            bool looking=look<plan.Looks.Length;
            if(!motor.HasArrived)
            {
                if(looking && time>LookPatience){look++;BrowseNext();}
                else Timeout();
                return;
            }
            if (plan.ServiceSeconds > 0f) { motor.Stop(); serviceContact = false; Change(PedestrianState.UsingService); return; }
            if(!browsing){browsing=true;time=0;motor.Stop();}
            if(time<plan.BrowseSeconds*(looking?LookFraction:1f))return;
            if(looking){look++;BrowseNext();return;}
            if (session.BrowsingOnly) BeginExit(direct: true);
            else if (!OrdersFood) Change(PedestrianState.PickingUp);
            else if (service.PickUp(id)) Change(PedestrianState.WaitingForSpace);
            else Fail();
        }

        internal bool ConfirmServiceContact()
        {
            if (!WaitingForServiceContact) return false;
            serviceContact = true;
            time = 0f;
            return true;
        }

        private void JoinBarter()
        {
            int place = lanes.Choose();
            if (place < 0 || place >= plan.Counters.Length || !lanes[place].TryJoin(id)) return;
            lane = place;
            Change(PedestrianState.ApproachingBarter);
            Move(plan.Counters[place]);
        }

        public bool AcceptBarterCash()
        {
            if (State != PedestrianState.Bartering || !plan.Barter || !service.CompleteBarter(id)) return false;
            plan.WalletCents = session.WalletCents;
            return true;
        }

        public bool FinishBarter()
        {
            if (State != PedestrianState.Bartering || !plan.Barter || session?.Stage != ShoppingStage.Collected) return false;
            point = plan.OneVisit ? plan.Exit.Length - 1 : 0;
            Change(PedestrianState.ClearingCounter);
            Move(plan.Exit[point]);
            return true;
        }

        internal void ClearBarterCounter()
        {
            if (!plan.Barter || State != PedestrianState.ClearingCounter) return;
            lanes.Release(id);
            service.Release(id);
            Change(PedestrianState.Leaving);
        }

        public void CancelBarter()
        {
            if (State == PedestrianState.Bartering) BeginExit(direct: true);
        }
        private bool BeginSession()
            => service.TryBegin(id, plan.WalletCents, out session, !plan.Buys, plan.PreferredStation)
                || (plan.OneVisit && service.TryBegin(id, plan.WalletCents, out session, true, plan.PreferredStation));

        private void BrowseNext()
        {
            while (look < plan.Looks.Length && plan.Looks[look] == session.Station) look++;
            browsing = false;
            Move(plan.BrowseStations[BrowsingStation]);
        }
        private void NextExit(){Change(PedestrianState.Leaving);if(++point<plan.Exit.Length)Move(plan.Exit[point]);else {motor.Stop();FinishVisit();}}
        private void FinishVisit() => Change(plan.OneVisit ? PedestrianState.Completed : PedestrianState.Resting);
        public void TryLeaveVisit()
        {
            if (!plan.OneVisit || plan.Exit.Length == 0
                || (State != PedestrianState.Failed && State != PedestrianState.ClearingCounter && State != PedestrianState.Leaving)) return;
            lanes.Release(id);
            ReleaseFittingRoom();
            ReleaseSeat();
            service.Release(id);
            if (!HoldingBag) session = null;
            LeaveDirectly();
        }
        public void CancelInteraction()
        {
            if (!Interaction) return;
            service.CancelUncollected(id);
            if (session != null) plan.WalletCents = session.WalletCents;
            BeginExit();
        }

        internal void AbandonUnavailablePurchase()
        {
            if (session == null || session.BrowsingOnly || HoldingBag) return;
            service.CancelUncollected(id);
            plan.WalletCents = session.WalletCents;
            BeginExit(direct: true);
        }
        public void ReturnFromEntrance()
        {
            if (!plan.OneVisit || State != PedestrianState.Entering) return;
            lanes.Release(id);
            service.Release(id);
            session = null;
            point = plan.Exit.Length - 1;
            Change(PedestrianState.Leaving);
            Move(plan.Exit[point]);
        }
        private void BeginExit(bool direct = false)
        {
            lanes.Release(id);
            ReleaseFittingRoom();
            ReleaseSeat();
            service.Release(id);
            session = null;
            if (plan.Exit.Length == 0) { FinishVisit(); return; }
            if (direct && plan.OneVisit) { LeaveDirectly(); return; }
            point = 0;
            Change(PedestrianState.Leaving);
            Move(plan.Exit[point]);
        }

        private void LeaveWithMeal()
        {
            ReleaseSeat();
            point = 0;
            Change(PedestrianState.Leaving);
            Move(plan.Exit[point]);
        }
        private void LeaveDirectly()
        {
            point = plan.Exit.Length - 1;
            Change(PedestrianState.Leaving);
            Move(plan.Exit[point]);
        }
        private void UpdateQueue(){int i=lane<0?-1:lanes[lane].IndexOf(id);if(i<0 || i>=plan.Queues[lane].Length){Fail();return;}if(i!=queueIndex){queueIndex=i;Move(plan.Queues[lane][i]);}}
        // Cada caja tiene su fila con lugar para todos los que admite.
        private bool QueuesFit(){if(plan.ServiceSeconds>0f)return true;if(plan.Queues.Length<lanes.Count)return false;for(int i=0;i<lanes.Count;i++)if(plan.Queues[i]==null || plan.Queues[i].Length<lanes[i].Capacity)return false;return true;}
        private bool Timeout(){if(time<=plan.TravelTimeout)return false;Fail();return true;}
        private void Move(CityPoint p){time=0;if(!motor.MoveTo(p))Fail();}
        private void Change(PedestrianState state){State=state;time=0;StateChanged?.Invoke(state);}
        private void ReleaseFittingRoom()
        {
            if (fittingRoom < 0) return;
            plan.FittingRooms.Release(fittingRoom, id);
            fittingRoom = -1;
        }
        private void ReleaseSeat()
        {
            plan.Dining?.Release(DiningSeat, id);
            DiningSeat = -1;
            TableService = false;
        }

        private void Fail(){RefundPendingMeal();ReleaseFittingRoom();ReleaseSeat();lanes.Release(id);service.Release(id);motor.Stop();Change(PedestrianState.Failed);Failed?.Invoke();}
        public void Reset(){RefundPendingMeal();ReleaseFittingRoom();ReleaseSeat();lanes.Release(id);service.Release(id);motor.Stop();session=null;queueIndex=-1;lane=-1;Change(PedestrianState.Inactive);}
    }
}
