using System.Security.Claims;
using FluxoCaixa.Lancamentos.Api.Aplicacao;
using Microsoft.AspNetCore.Mvc;

namespace FluxoCaixa.Lancamentos.Api.Endpoints;

public static class LancamentosEndpoints
{
    public static void MapLancamentosEndpoints(this IEndpointRouteBuilder app)
    {
        var lancamentos = app.MapGroup("/api/lancamentos")
            .RequireAuthorization()
            .RequireRateLimiting("padrao")
            .WithTags("Lançamentos");

        lancamentos.MapPost("/", async (
            RegistrarLancamentoRequest req,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ClaimsPrincipal user, LancamentoService service, CancellationToken ct) =>
        {
            var (lancamento, criado) = await service.RegistrarAsync(req, Usuario(user), idempotencyKey, ct);
            var resposta = LancamentoResponse.De(lancamento);
            return criado
                ? Results.Created($"/api/lancamentos/{lancamento.Id}", resposta)
                : Results.Ok(resposta);
        }).RequireAuthorization(Politicas.Registrar);

        lancamentos.MapGet("/", async (
            DateOnly de, DateOnly ate, int? pagina, int? tamanho,
            LancamentoService service, CancellationToken ct) =>
            Results.Ok(await service.ListarAsync(de, ate, pagina ?? 1, tamanho ?? 50, ct)))
            .RequireAuthorization(Politicas.Consultar);

        lancamentos.MapGet("/{id:guid}", async (Guid id, LancamentoService service, CancellationToken ct) =>
        {
            var lancamento = await service.ObterAsync(id, ct);
            return lancamento is null ? Results.NotFound() : Results.Ok(LancamentoResponse.De(lancamento));
        }).RequireAuthorization(Politicas.Consultar);

        lancamentos.MapPost("/{id:guid}/estorno", async (
            Guid id, ClaimsPrincipal user, LancamentoService service, CancellationToken ct) =>
        {
            var estorno = await service.EstornarAsync(id, Usuario(user), ct);
            return estorno is null
                ? Results.NotFound()
                : Results.Created($"/api/lancamentos/{estorno.Id}", LancamentoResponse.De(estorno));
        }).RequireAuthorization(Politicas.Estornar);

        lancamentos.MapPost("/{id:guid}/ajustes", async (
            Guid id, AjusteRequest req, ClaimsPrincipal user, LancamentoService service, CancellationToken ct) =>
        {
            var ajuste = await service.AjustarAsync(id, req, Usuario(user), ct);
            return ajuste is null
                ? Results.NotFound()
                : Results.Created($"/api/lancamentos/{ajuste.Id}", LancamentoResponse.De(ajuste));
        }).RequireAuthorization(Politicas.Ajustar);

        var fechamentos = app.MapGroup("/api/fechamentos")
            .RequireAuthorization()
            .RequireRateLimiting("padrao")
            .WithTags("Fechamentos");

        fechamentos.MapPost("/", async (
            FechamentoRequest req, ClaimsPrincipal user, LancamentoService service, CancellationToken ct) =>
            Results.Ok(FechamentoResponse.De(await service.FecharAsync(req.Data, Usuario(user), ct))))
            .RequireAuthorization(Politicas.Fechar);

        fechamentos.MapGet("/ultimo", async (LancamentoService service, CancellationToken ct) =>
            Results.Ok(FechamentoResponse.De(await service.ObterSituacaoAsync(ct))))
            .RequireAuthorization(Politicas.Consultar);
    }

    private static string Usuario(ClaimsPrincipal user) => user.Identity?.Name ?? "desconhecido";
}