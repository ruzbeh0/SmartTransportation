# Route-policy regression checks

Run from the repository root with the installed .NET 11 SDK:

```powershell
dotnet run --project tests/RoutePoliciesRegression/RoutePoliciesRegression.csproj --configuration Release
```

The harness links the actual route-only ModifiedSystem and RouteModifierInitializeSystem helper. Its 33 checks execute the production scheduled job against entity/buffer contract doubles, with jobs deferred until dependency completion and separate policy-buffer change versions.

Coverage includes fares and headways below/above vanilla slider ranges, normal interpolation, inactive and fixed policies, absolute/relative/inverse-relative composition, repeated refresh without compounding, same-pass effects from accepted final policy buffers, change gating, first/load/explicit refresh, Created/Updated markers, excluded preview/deleted/non-route entities, unrelated empty-policy buffers, native last-policy removal, disabled processing, teardown, out-of-range physical-effect roundtrips, and finite zero-width range handling.

The teardown native helper is a saturated contract double. Its test establishes that production teardown delegates to the vanilla helper and preserves policy adjustments, not independent execution of the game implementation. Native policy acceptance/exclusivity/visitor checks and leisure bonuses are not reimplemented in this harness: vanilla owns those behaviors, while the production job reads its final Policy buffers. The actual update-system registration and native policy executor still need in-game validation.

These are deterministic compatibility checks outside Unity, not proof of live ECS scheduling, Gameface UI behavior, game save compatibility or large-city performance. No game files are installed by this test project.
