using Microsoft.AspNetCore.Identity;

namespace CIM.Repository.Entities;

public class ApplicationUser : IdentityUser
{
    public string FirstName { get; set; } = string.Empty;
    
}
