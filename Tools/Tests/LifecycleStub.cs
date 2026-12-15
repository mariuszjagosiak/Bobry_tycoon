// The tests compile the game scripts without Unity: this stands in for the attribute that Unity 6.7 asks for on classes with static fields.
namespace Unity.Scripting.LifecycleManagement
{
    [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Struct | System.AttributeTargets.Field | System.AttributeTargets.Property | System.AttributeTargets.Event)]
    public sealed class NoAutoStaticsCleanupAttribute : System.Attribute { }
}
