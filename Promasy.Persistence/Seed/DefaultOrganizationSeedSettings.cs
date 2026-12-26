namespace Promasy.Persistence.Seed;

/// <summary>
/// Organization and administrator to create on start. All values are required when the seed is enabled.
/// </summary>
internal class DefaultOrganizationSeedSettings
{
    public bool EnableSeedDefaults { get; set; }
    public string Organization { get; set; }
    public string Department { get; set; }
    public string SubDepartment { get; set; }
    public string AdministratorUsername { get; set; }
    public string AdministratorPassword { get; set; }
}