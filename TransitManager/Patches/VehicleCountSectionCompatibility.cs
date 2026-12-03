using System;
using System.Reflection;
using Colossal.UI.Binding;
using Game.Pathfind;
using Game.Prefabs;
using Game.Routes;
using Game.UI.InGame;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;

namespace SmartTransportation.Patches
{
    internal static class VehicleCountSectionCompatibility
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public |
            BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;

        internal static void Validate()
        {
            Type section = typeof(VehicleCountSection);
            RequireMethod(section, "Visible", typeof(bool));
            RequireMethod(section, "OnSetVehicleCount", typeof(void), typeof(float));
            RequireMethod(section, "OnUpdate", typeof(void));
            RequireMethod(section, "OnWriteProperties", typeof(void), typeof(IJsonWriter));

            RequireField(section, "m_PoliciesUISystem", typeof(PoliciesUISystem));
            RequireField(section, "m_VehicleCountPolicy", typeof(Entity));
            RequireField(section, "m_IntResults", typeof(NativeArray<int>));
            RequireField(section, "m_DurationResult", typeof(NativeReference<float>));
            RequireProperty(section, "vehicleCountMin", typeof(int));
            RequireProperty(section, "vehicleCountMax", typeof(int));
            RequireProperty(section, "vehicleCount", typeof(int));
            RequireProperty(section, "activeVehicles", typeof(int));
            RequireProperty(section, "stableDuration", typeof(float));
            RequireProperty(section, "selectedEntity", typeof(Entity));
            RequireProperty(section, "selectedPrefab", typeof(Entity));
            RequireProperty(section, "visible", typeof(bool), writable: true);
            RequireProperty(section, "Dependency", typeof(JobHandle), writable: true);

            FieldInfo handles = section.GetField("__TypeHandle", Flags);
            if (handles == null)
                throw new MissingFieldException(section.FullName, "__TypeHandle");
            Type handleType = handles.FieldType;
            RequireField(handleType, "__Game_Prefabs_TransportLineData_RO_ComponentLookup", typeof(ComponentLookup<TransportLineData>));
            RequireField(handleType, "__Game_Prefabs_PolicySliderData_RO_ComponentLookup", typeof(ComponentLookup<PolicySliderData>));
            RequireField(handleType, "__Game_Routes_VehicleTiming_RO_ComponentLookup", typeof(ComponentLookup<VehicleTiming>));
            RequireField(handleType, "__Game_Pathfind_PathInformation_RO_ComponentLookup", typeof(ComponentLookup<PathInformation>));
            RequireField(handleType, "__Game_Routes_RouteVehicle_RO_BufferLookup", typeof(BufferLookup<RouteVehicle>));
            RequireField(handleType, "__Game_Routes_RouteWaypoint_RO_BufferLookup", typeof(BufferLookup<RouteWaypoint>));
            RequireField(handleType, "__Game_Routes_RouteSegment_RO_BufferLookup", typeof(BufferLookup<RouteSegment>));
            RequireField(handleType, "__Game_Routes_RouteModifier_RO_BufferLookup", typeof(BufferLookup<RouteModifier>));
            RequireField(handleType, "__Game_Prefabs_RouteModifierData_RO_BufferLookup", typeof(BufferLookup<RouteModifierData>));
        }

        private static void RequireMethod(Type type, string name, Type returnType, params Type[] parameters)
        {
            MethodInfo method = type.GetMethod(name, Flags, null, parameters, null);
            if (method == null || method.ReturnType != returnType)
                throw new MissingMethodException(type.FullName, name);
        }

        private static void RequireField(Type type, string name, Type expectedType)
        {
            FieldInfo field = type.GetField(name, Flags);
            if (field == null || field.FieldType != expectedType)
                throw new MissingFieldException(type.FullName, name + " : " + expectedType.FullName);
        }

        private static void RequireProperty(Type type, string name, Type expectedType, bool writable = false)
        {
            PropertyInfo property = type.GetProperty(name, Flags);
            if (property == null || property.PropertyType != expectedType || property.GetGetMethod(true) == null ||
                (writable && property.GetSetMethod(true) == null))
                throw new MissingMemberException(type.FullName, name + " : " + expectedType.FullName);
        }
    }
}
