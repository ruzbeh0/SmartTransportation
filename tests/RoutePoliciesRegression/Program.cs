using Game.Common;
using Game.Policies;
using Game.Prefabs;
using Game.Routes;
using SmartTransportation.Systems;
using Unity.Entities;
using RouteSystem = SmartTransportation.Systems.ModifiedSystem;

int checks = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
bool Near(float actual, float expected) => Math.Abs(actual - expected) < 0.0001f;
var world = new World(); var em = world.EntityManager;
Entity PolicyPrefab(RouteModifierType type, ModifierValueMode mode, float deltaMin, float deltaMax, bool slider = true)
{
    var entity = em.CreateEntity();
    if (slider) em.SetComponentData(entity, new PolicySliderData { m_Range = new(0, 10) });
    em.AddBuffer<RouteModifierData>(entity).Add(new() { m_Type = type, m_Mode = mode, m_Range = new(deltaMin, deltaMax) });
    return entity;
}
Entity RouteEntity(params Policy[] policies)
{
    var entity = em.CreateEntity(typeof(Route));
    var buffer = em.AddBuffer<Policy>(entity); foreach (var policy in policies) buffer.Add(policy);
    em.AddBuffer<RouteModifier>(entity);
    return entity;
}
Policy Active(Entity policy, float adjustment) => new(policy, PolicyFlags.Active, adjustment);
float Delta(Entity route, RouteModifierType type, bool relative = false)
{
    var values = em.GetBuffer<RouteModifier>(route);
    return relative ? values[(int)type].m_Delta.y : values[(int)type].m_Delta.x;
}
var fare = PolicyPrefab(RouteModifierType.TicketPrice, ModifierValueMode.Absolute, 0, 100);
var interval = PolicyPrefab(RouteModifierType.VehicleInterval, ModifierValueMode.Absolute, 0, 20);
var relative = PolicyPrefab(RouteModifierType.VehicleInterval, ModifierValueMode.Relative, 0, 1);
var inverse = PolicyPrefab(RouteModifierType.VehicleInterval, ModifierValueMode.InverseRelative, 0, 1);
var fixedFare = PolicyPrefab(RouteModifierType.TicketPrice, ModifierValueMode.Absolute, 7, 99, false);
var above = RouteEntity(Active(fare, 15), Active(interval, 15));
var below = RouteEntity(Active(fare, -5), Active(interval, -5));
var normal = RouteEntity(Active(fare, 5));
var compound = RouteEntity(Active(relative, 5), Active(relative, 5));
var reciprocal = RouteEntity(Active(inverse, 10));
var mixed = RouteEntity(Active(interval, 5), Active(relative, 5));
var inactive = RouteEntity(new Policy(fare, 0, 15));
var constant = RouteEntity(Active(fixedFare, 123));
var empty = RouteEntity(); em.GetBuffer<RouteModifier>(empty).Add(new() { m_Delta = new(321, 0) });
var deleted = RouteEntity(Active(fare, 15)); em.AddComponent<Deleted>(deleted);
var temp = RouteEntity(Active(fare, 15)); em.AddComponent<Game.Tools.Temp>(temp);
var nonRoute = em.CreateEntity(); em.AddBuffer<Policy>(nonRoute).Add(Active(fare, 15)); em.AddBuffer<RouteModifier>(nonRoute);
var system = new RouteSystem(); system.Initialize(world); system.Tick();
Check(Near(Delta(above, RouteModifierType.TicketPrice), 150), "Fare extrapolates above slider range");
Check(Near(Delta(above, RouteModifierType.VehicleInterval), 30), "Headway extrapolates above slider range");
Check(Near(Delta(below, RouteModifierType.TicketPrice), -50), "Fare extrapolates below slider range");
Check(Near(Delta(below, RouteModifierType.VehicleInterval), -10), "Headway extrapolates below slider range");
Check(Near(Delta(normal, RouteModifierType.TicketPrice), 50), "Ordinary in-range interpolation retained");
Check(Near(Delta(compound, RouteModifierType.VehicleInterval, true), 1.25f), "Multiple relative policies compose multiplicatively");
Check(Near(Delta(reciprocal, RouteModifierType.VehicleInterval, true), -0.5f), "Inverse-relative mode produces reciprocal interval");
Check(Near(Delta(mixed, RouteModifierType.VehicleInterval), 10) && Near(Delta(mixed, RouteModifierType.VehicleInterval, true), 0.5f), "Absolute and relative effects occupy separate channels");
Check(em.GetBuffer<RouteModifier>(inactive).Length == 0, "Inactive policy contributes nothing");
Check(Near(Delta(constant, RouteModifierType.TicketPrice), 7), "No-slider policy uses declared fixed delta");
Check(Near(Delta(empty, RouteModifierType.TicketPrice), 321), "First refresh preserves unrelated empty-policy route buffer");
Check(em.GetBuffer<RouteModifier>(deleted).Length == 0 && em.GetBuffer<RouteModifier>(temp).Length == 0, "Deleted and preview routes excluded");
Check(em.GetBuffer<RouteModifier>(nonRoute).Length == 0, "Non-route policy scope untouched");
system.RequestRefresh(); system.Tick();
Check(Near(Delta(compound, RouteModifierType.VehicleInterval, true), 1.25f), "Repeated refresh never compounds previous modifier result");

// Sentinels allow observing whether the production job actually executes.
var target = em.GetBuffer<RouteModifier>(normal); target[0] = new() { m_Delta = new(900, 0) };
system.Tick(); Check(Near(Delta(normal, RouteModifierType.TicketPrice), 900), "Unchanged policy chunk skips rebuild");
var normalPolicies = em.GetBuffer<Policy>(normal); normalPolicies[0] = Active(fare, 6);
system.Tick(); Check(Near(Delta(normal, RouteModifierType.TicketPrice), 60), "Policy changes rebuild during the same system pass");
target[0] = new() { m_Delta = new(901, 0) }; em.AddComponent<Created>(normal);
system.Tick(); Check(Near(Delta(normal, RouteModifierType.TicketPrice), 60), "Created marker triggers rebuild"); em.RemoveComponent<Created>(normal);
target[0] = new() { m_Delta = new(902, 0) }; em.AddComponent<Updated>(normal);
system.Tick(); Check(Near(Delta(normal, RouteModifierType.TicketPrice), 60), "Updated marker triggers rebuild"); em.RemoveComponent<Updated>(normal);
target[0] = new() { m_Delta = new(903, 0) }; system.Loaded();
system.Tick(); Check(Near(Delta(normal, RouteModifierType.TicketPrice), 60), "Load requests refresh of unchanged policy buffers");
target[0] = new() { m_Delta = new(904, 0) }; system.RequestRefresh();
system.Tick(); Check(Near(Delta(normal, RouteModifierType.TicketPrice), 60), "Explicit re-enable request refreshes existing route");

// The route system sees accepted final buffers, not requested policy events.
var accepted = em.GetBuffer<Policy>(normal); accepted.Clear(); accepted.Add(Active(fare, 2));
system.Tick(); Check(Near(Delta(normal, RouteModifierType.TicketPrice), 20), "Native accepted final policy buffer determines custom effect");
target[0] = new() { m_Delta = new(905, 0) }; // rejected event does not change Policy
system.Tick(); Check(Near(Delta(normal, RouteModifierType.TicketPrice), 905), "Rejected request does not create an unaccepted effect");
accepted.Clear(); target.Clear(); // native removes the last policy and clears its effect
system.Tick(); Check(target.Length == 0, "Last-policy removal does not resurrect old custom delta");

// Request physical effects outside vanilla's slider range, convert them back,
// then run the real route job to establish end-to-end policy/effect roundtrips.
var headwayData = em.GetBuffer<RouteModifierData>(interval)[0];
var sliderData = em.GetComponentData<PolicySliderData>(interval);
float extendedAdjustment = SmartTransportation.Systems.RouteModifierInitializeSystem.RouteModifierRefreshData.GetPolicyAdjustmentFromModifierDelta(headwayData, 30, sliderData);
var roundtrip = RouteEntity(Active(interval, extendedAdjustment)); system.Tick();
Check(Near(extendedAdjustment, 15) && Near(Delta(roundtrip, RouteModifierType.VehicleInterval), 30), "Above-range physical headway survives reverse conversion and route refresh");
float reducedAdjustment = SmartTransportation.Systems.RouteModifierInitializeSystem.RouteModifierRefreshData.GetPolicyAdjustmentFromModifierDelta(headwayData, -10, sliderData);
var roundtripPolicies = em.GetBuffer<Policy>(roundtrip); roundtripPolicies[0] = Active(interval, reducedAdjustment); system.Tick();
Check(Near(reducedAdjustment, -5) && Near(Delta(roundtrip, RouteModifierType.VehicleInterval), -10), "Below-range physical headway survives reverse conversion and route refresh");
var fareData = em.GetBuffer<RouteModifierData>(fare)[0];
float fareAdjustment = SmartTransportation.Systems.RouteModifierInitializeSystem.RouteModifierRefreshData.GetPolicyAdjustmentFromModifierDelta(fareData, 150, sliderData);
roundtripPolicies[0] = Active(fare, fareAdjustment); system.Tick();
Check(Near(fareAdjustment, 15) && Near(Delta(roundtrip, RouteModifierType.TicketPrice), 150), "Extended fare remains consistent in both helper directions");
var flatModifier = headwayData; flatModifier.m_Range = new(4, 4);
Check(SmartTransportation.Systems.RouteModifierInitializeSystem.RouteModifierRefreshData.GetPolicyAdjustmentFromModifierDelta(flatModifier, 1000, new() { m_Range = new(3, 9) }) == 3,
    "Zero-width modifier range returns a finite declared slider minimum");
var fixedSlider = PolicyPrefab(RouteModifierType.VehicleInterval, ModifierValueMode.Absolute, 4, 20);
em.SetComponentData(fixedSlider, new PolicySliderData { m_Range = new(7, 7) });
var fixedSliderRoute = RouteEntity(Active(fixedSlider, 1000)); system.Tick();
Check(Near(Delta(fixedSliderRoute, RouteModifierType.VehicleInterval), 4), "Zero-width slider range uses finite declared modifier minimum");
var inverseData = em.GetBuffer<RouteModifierData>(inverse)[0];
float inverseDelta = SmartTransportation.Systems.RouteModifierInitializeSystem.RouteModifierRefreshData.GetDeltaFromModifier(em.GetBuffer<RouteModifier>(reciprocal)[1], inverseData);
Check(Near(inverseDelta, 1), "Inverse-relative result converts back to requested physical modifier");

SmartTransportation.Mod.m_Setting = null;
var abovePolicies = em.GetBuffer<Policy>(above); abovePolicies[0] = Active(fare, 20);
system.Tick(); Check(Near(Delta(above, RouteModifierType.TicketPrice), 150), "Disposed mod stops route processing");
SmartTransportation.Mod.m_Setting = new();
system.RestoreVanillaModifiers();
Check(Near(Delta(above, RouteModifierType.TicketPrice), 100) && Near(Delta(above, RouteModifierType.VehicleInterval), 20), "Disposal delegates restoration to saturated native contract");
Check(Near(Delta(empty, RouteModifierType.TicketPrice), 321), "Disposal preserves unrelated empty-policy modifier buffer");
Check(em.GetBuffer<Policy>(above)[0].m_Adjustment == 20, "Native restoration leaves saved policy adjustments untouched");
Console.WriteLine($"PASS: {checks} route-policy regression checks (production systems/jobs with engine contract doubles).");
