using CIM.Contracts.DTOs.Auth;

namespace CIM.Services.Interfaces;
public interface IAuthService
{
 
    Task<(bool Success, string? ErrorMessage)> RegisterAsync(RegisterRequest request);

    Task<LoginResponse?> LoginAsync(LoginRequest request);
}
