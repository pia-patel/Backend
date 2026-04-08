using CIM.Contracts.DTOs.Auth;
using CIM.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace CIM.API.Controllers;


[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(IAuthService authService, ILogger<AuthController> logger)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

  
    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        try
        {
            if (request == null)
            {
                _logger.LogWarning("Register called with null request");
                return BadRequest(new { error = "Request body is required" });
            }

            _logger.LogInformation("Attempting to register user with email: {Email}", request.Email);

            var (success, errorMessage) = await _authService.RegisterAsync(request);

            if (!success)
            {
                _logger.LogWarning("Registration failed for email {Email}: {ErrorMessage}", request.Email, errorMessage);
                return BadRequest(new { error = errorMessage ?? "Registration failed" });
            }

            _logger.LogInformation("User registered successfully with email: {Email}", request.Email);
            return StatusCode(StatusCodes.Status201Created, new { message = "User registered successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error during user registration for email: {Email}", request?.Email);
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred during registration" });
        }
    }

   
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        try
        {
            if (request == null)
            {
                _logger.LogWarning("Login called with null request");
                return BadRequest(new { error = "Request body is required" });
            }

            _logger.LogInformation("Login attempt for email: {Email}", request.Email);

            var response = await _authService.LoginAsync(request);

            if (response == null)
            {
                _logger.LogWarning("Login failed for email: {Email} - Invalid credentials", request.Email);
                return Unauthorized(new { error = "Invalid email or password" });
            }

            _logger.LogInformation("User logged in successfully: {Email}", request.Email);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error during login for email: {Email}", request?.Email);
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred during login" });
        }
    }
}
