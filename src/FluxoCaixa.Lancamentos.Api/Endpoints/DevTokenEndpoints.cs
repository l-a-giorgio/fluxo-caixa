using System.Security.Claims;
using System.Text;
using FluxoCaixa.Lancamentos.Api.Aplicacao;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FluxoCaixa.Lancamentos.Api.Endpoints;

public record TokenRequest(string Usuario, string Perfil);

public static class DevTokenEndpoints
{
    public static void MapDevTokenEndpoints(this IEndpointRouteBuilder app, IConfiguration config)
    {
        app.MapPost("/dev/token", (TokenRequest req) =>
        {
            if (string.IsNullOrWhiteSpace(req.Usuario) || !Perfis.Todos.Contains(req.Perfil))
                return Results.BadRequest($"Perfis válidos: {string.Join(", ", Perfis.Todos)}");

            var chave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Auth:SigningKey"]!));

            var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = config["Auth:Issuer"],
                Audience = config["Auth:Audience"],
                Expires = DateTime.UtcNow.AddHours(8),
                Subject = new ClaimsIdentity(
                [
                    new Claim("sub", req.Usuario),
                    new Claim("name", req.Usuario),
                    new Claim("role", req.Perfil)
                ]),
                SigningCredentials = new SigningCredentials(chave, SecurityAlgorithms.HmacSha256)
            });

            return Results.Ok(new { token });
        })
        .AllowAnonymous()
        .WithTags("Desenvolvimento");
    }
}