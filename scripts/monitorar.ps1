# Monitora os bancos de Lançamentos e Consolidado durante os testes.
# Executar na raiz do projeto. Ctrl+C para sair.

$sqlLancamentos = @'
SELECT "DataCompetencia" AS data, "Tipo" AS tipo, "Valor" AS valor,
       "Natureza" AS natureza, "Descricao" AS descricao
  FROM lancamento
 ORDER BY "CriadoEm";
SELECT (SELECT count(*) FROM "OutboxMessage") AS outbox_pendente,
       (SELECT "DataUltimoFechamento" FROM controle_fechamento) AS ultimo_fechamento;
'@

$sqlConsolidado = @'
SELECT data, total_creditos AS creditos, total_debitos AS debitos,
       resultado_dia AS resultado, saldo_acumulado AS acumulado
  FROM saldo_diario
 ORDER BY data;
SELECT (SELECT count(*) FROM lancamento_consolidado) AS lancamentos_consolidados,
       (SELECT data_ultimo_fechamento FROM controle_fechamento) AS ultimo_fechamento;
'@

while ($true) {
    Clear-Host
    Write-Host "=== $(Get-Date -Format 'HH:mm:ss') | BANCO DE LANCAMENTOS ===" -ForegroundColor Cyan
    $sqlLancamentos | docker compose exec -T postgres-lancamentos psql -U postgres -d lancamentos -q
    Write-Host "=== BANCO DO CONSOLIDADO ===" -ForegroundColor Green
    $sqlConsolidado | docker compose exec -T postgres-consolidado psql -U postgres -d consolidado -q
    Start-Sleep -Seconds 3
}