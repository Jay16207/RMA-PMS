using System.Text.Encodings.Web;
using CaPms.Application.DTOs.Auth;
using CaPms.Application.DTOs.Common;
using CaPms.Application.Interfaces;
using CaPms.Domain.Entities.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CaPms.Api.Controllers.V1;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IRbacService _rbacService;
    private readonly UrlEncoder _urlEncoder;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        IRbacService rbacService,
        UrlEncoder urlEncoder,
        ILogger<AuthController> logger)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _rbacService = rbacService;
        _urlEncoder = urlEncoder;
        _logger = logger;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), 423)]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null || user.DeletedAt.HasValue || !user.IsActive)
        {
            _logger.LogWarning("Login failed: user not found or inactive for {Email}", request.Email);
            return Unauthorized(new ProblemDetails
            {
                Title = "Authentication Failed",
                Detail = "Invalid email or password.",
                Status = StatusCodes.Status401Unauthorized
            });
        }

        var result = await _signInManager.PasswordSignInAsync(
            user, request.Password,
            isPersistent: false,
            lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            _logger.LogWarning("Account locked out for {Email}", request.Email);
            return StatusCode(423, new ProblemDetails
            {
                Title = "Account Locked",
                Detail = "Too many failed login attempts. Please try again after 15 minutes.",
                Status = 423
            });
        }

        if (result.RequiresTwoFactor)
        {
            return Ok(new LoginResponseDto("Two-factor authentication required.", true, null));
        }

        if (!result.Succeeded)
        {
            var accessFailed = await _userManager.GetAccessFailedCountAsync(user);
            var remaining = Math.Max(0, 5 - accessFailed);
            return Unauthorized(new ProblemDetails
            {
                Title = "Authentication Failed",
                Detail = $"Invalid email or password. Remaining attempts: {remaining}.",
                Status = StatusCodes.Status401Unauthorized
            });
        }

        user.LastLoginAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        var info = await BuildUserAuthInfoAsync(user);
        return Ok(new LoginResponseDto("Login successful", false, info));
    }

    [HttpPost("mfa/setup")]
    [Authorize]
    [ProducesResponseType(typeof(MfaSetupResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SetupMfa()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var key = await _userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await _userManager.ResetAuthenticatorKeyAsync(user);
            key = await _userManager.GetAuthenticatorKeyAsync(user);
        }

        var uri = $"otpauth://totp/{_urlEncoder.Encode("CA-PMS")}:{_urlEncoder.Encode(user.Email!)}?secret={key}&issuer={_urlEncoder.Encode("CA-PMS")}&digits=6";
        return Ok(new MfaSetupResponseDto(key!, uri));
    }

    [HttpPost("mfa/verify")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyMfa([FromBody] MfaVerifyRequestDto request)
    {
        var code = request.Code.Replace(" ", string.Empty).Replace("-", string.Empty);

        // Case 1: Authenticated user enabling MFA
        if (User.Identity?.IsAuthenticated == true)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var isValid = await _userManager.VerifyTwoFactorTokenAsync(
                currentUser, _userManager.Options.Tokens.AuthenticatorTokenProvider, code);

            if (!isValid)
                return BadRequest(new ProblemDetails { Title = "Invalid Code", Detail = "Verification code is invalid.", Status = 400 });

            await _userManager.SetTwoFactorEnabledAsync(currentUser, true);
            var info = await BuildUserAuthInfoAsync(currentUser);
            return Ok(new LoginResponseDto("MFA enabled successfully", false, info));
        }

        // Case 2: Completing 2FA sign-in
        var twoFactorUser = await _signInManager.GetTwoFactorAuthenticationUserAsync();
        if (twoFactorUser == null)
            return Unauthorized(new ProblemDetails { Title = "Session Expired", Detail = "Please sign in again.", Status = 401 });

        var signInResult = await _signInManager.TwoFactorAuthenticatorSignInAsync(code, false, false);
        if (!signInResult.Succeeded)
            return BadRequest(new ProblemDetails { Title = "Invalid Code", Detail = "Invalid authenticator code.", Status = 400 });

        twoFactorUser.LastLoginAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(twoFactorUser);
        var authInfo = await BuildUserAuthInfoAsync(twoFactorUser);
        return Ok(new LoginResponseDto("MFA verification successful", false, authInfo));
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return Ok(new MessageResponse("Logged out successfully"));
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserAuthInfoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        return Ok(await BuildUserAuthInfoAsync(user));
    }

    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequestDto request)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Password Change Failed",
                Detail = string.Join("; ", result.Errors.Select(e => e.Description)),
                Status = StatusCodes.Status400BadRequest
            });
        }

        user.PasswordChangedAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);
        await _signInManager.RefreshSignInAsync(user);

        return Ok(new MessageResponse("Password changed successfully"));
    }

    private async Task<UserAuthInfoDto> BuildUserAuthInfoAsync(ApplicationUser user)
    {
        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var perms = await _rbacService.GetUserPermissionsAsync(user.Id);
        return new UserAuthInfoDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.Designation,
            user.EmployeeCode,
            user.FirmId,
            user.BranchId,
            user.IsActive,
            user.TwoFactorEnabled,
            user.LastLoginAt,
            roles,
            perms.Select(p => new ModulePermissionDto(p.Module, p.Action)).ToList()
        );
    }
}
