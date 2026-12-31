namespace EduCare.Modules.Identity.Contracts;

/// <summary>
/// Public contract surface for the Identity &amp; Access module (R1).
/// Shared RBAC/session contracts live in BuildingBlocks.Abstractions.Security so all
/// modules enforce permissions with zero cross-module dependencies.
/// </summary>
public static class IdentityModuleInfo
{
    public const string Name = "Identity";
    public const string TargetRelease = "R1";
}
