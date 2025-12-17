
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.ComponentModel.DataAnnotations;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Secret key for JWT validation
var secretKey = "SuperSecretKey12345";
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));

/* ------------------- 1. ERROR HANDLING ------------------- */
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        var logger = app.Logger;
        logger.LogError(ex, "Unhandled exception occurred");

        context.Response.StatusCode = 500;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error = "Internal server error." });
    }
});

/* ------------------- 2. AUTHENTICATION ------------------- */
app.Use(async (context, next) =>
{
    var authHeader = context.Request.Headers["Authorization"].ToString();

    if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = "Unauthorized: Missing or invalid token." });
        return;
    }

    var token = authHeader.Substring("Bearer ".Length).Trim();
    var tokenHandler = new JwtSecurityTokenHandler();

    try
    {
        tokenHandler.ValidateToken(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = "MyApi",
            ValidAudience = "MyApiUsers",
            IssuerSigningKey = signingKey
        }, out var validatedToken);

        await next(); // token valid ? continue
    }
    catch (Exception ex)
    {
        var logger = app.Logger;
        logger.LogWarning("Token validation failed: {message}", ex.Message);
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = "Unauthorized: Invalid token." });
    }
});

/* ------------------- 3. LOGGING ------------------- */
app.Use(async (context, next) =>
{
    var logger = app.Logger;
    logger.LogInformation("Incoming Request: {method} {path}", context.Request.Method, context.Request.Path);

    await next();

    logger.LogInformation("Outgoing Response: {statusCode}", context.Response.StatusCode);
});

/* ------------------- CRUD ENDPOINTS ------------------- */
var users = new Dictionary<string, User>();

// CREATE
app.MapPost("/users", (User user) =>
{
    try
    {
        if (string.IsNullOrWhiteSpace(user.Id))
            return Results.BadRequest(new { message = "Id is required" });
        if (string.IsNullOrWhiteSpace(user.Name))
            return Results.BadRequest(new { message = "Name is required" });
        if (!new EmailAddressAttribute().IsValid(user.Email))
            return Results.BadRequest(new { message = "Invalid email format" });

        users[user.Id] = user;
        return Results.Ok(user);
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error creating user: {ex.Message}", statusCode: 500);
    }
});

// READ ALL
app.MapGet("/users", () =>
{
    try
    {
        return Results.Ok(users.Values);
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error fetching users: {ex.Message}", statusCode: 500);
    }
});

// READ BY ID
app.MapGet("/users/{id}", (string id) =>
{
    try
    {
        return users.TryGetValue(id, out var user)
            ? Results.Ok(user)
            : Results.NotFound(new { message = $"User with id {id} not found" });
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error fetching user: {ex.Message}", statusCode: 500);
    }
});

// UPDATE
app.MapPut("/users/{id}", (string id, User updatedUser) =>
{
    try
    {
        if (!users.ContainsKey(id))
            return Results.NotFound(new { message = $"User with id {id} not found" });
        if (string.IsNullOrWhiteSpace(updatedUser.Name))
            return Results.BadRequest(new { message = "Name is required" });
        if (!new EmailAddressAttribute().IsValid(updatedUser.Email))
            return Results.BadRequest(new { message = "Invalid email format" });

        updatedUser.Id = id;
        users[id] = updatedUser;
        return Results.Ok(updatedUser);
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error updating user: {ex.Message}", statusCode: 500);
    }
});

// DELETE
app.MapDelete("/users/{id}", (string id) =>
{
    try
    {
        if (!users.Remove(id))
            return Results.NotFound(new { message = $"User with id {id} not found" });

        return Results.Ok(new { message = $"User {id} deleted" });
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error deleting user: {ex.Message}", statusCode: 500);
    }
});

app.Run();

/* ------------------- MODEL ------------------- */
public class User
{
    [Required(ErrorMessage = "Id is required")]
    public string Id { get; set; }

    [Required(ErrorMessage = "Name is required")]
    [MinLength(2, ErrorMessage = "Name must be at least 2 characters")]
    public string Name { get; set; }

    [Required(ErrorMessage = "Email is required")]
    [EmailAddress(ErrorMessage = "Invalid email format")]
    public string Email { get; set; }
}
