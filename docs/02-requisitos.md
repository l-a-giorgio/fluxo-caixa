# 02 — Requisitos Funcionais e Não Funcionais

Este documento refina os requisitos a partir dos domínios e capacidades definidos em [01 — Domínios e Capacidades](01-dominios-e-capacidades.md).

## 1. Premissas

| ID | Premissa |
|----|----------|
| P01 | A solução atende um único comerciante |
| P02 | A moeda é o Real (BRL), com valores de até 2 casas decimais |
| P03 | O "dia" é definido pelo fuso horário GMT-3 (São Paulo/BR) |
| P04 | O volume estimado é de até 10.000 lançamentos por dia |
| P05 | O pico de 50 requisições por segundo de consultas ao serviço de consolidado diário |
| P06 | Os usuários são autenticados por um provedor de identidade externo (OIDC) |

## 2. Requisitos funcionais

### 2.1 Lançamentos

| ID | Requisito | Critérios de aceite |
|----|-----------|---------------------|
| RF01 | Registrar lançamento de crédito ou débito | Informar tipo, valor, data de competência e descrição; o lançamento recebe identificador único e registra usuário e data/hora |
| RF02 | Estornar lançamento | Gera um lançamento de sinal contrário vinculado ao original, na mesma data de competência; permitido apenas em dia aberto |
| RF03 | Registrar ajuste | Registra um lançamento no dia corrente vinculado a um lançamento de dia fechado; precisa ser justificado |
| RF04 | Consultar lançamentos | Listar lançamentos por data ou período, com paginação, incluindo estornos e ajustes |
| RF05 | Consultar lançamento por identificador | Retornar o lançamento com seus vínculos |
| RF06 | Fechar o dia | Encerra a data informada e todas as datas anteriores ainda abertas |
| RF07 | Consultar situação dos dias | Informar a data do último fechamento |

### 2.2 Consolidado

| ID | Requisito | Critérios de aceite |
|----|-----------|---------------------|
| RF08 | Calcular saldo diário | A cada evento recebido, atualizar total de créditos, total de débitos, resultado do dia e saldo acumulado da data de competência e das datas seguintes ainda abertas |
| RF09 | Consultar saldo diário consolidado | Retornar, para uma data, total de créditos, total de débitos, resultado do dia, saldo acumulado e situação (provisório ou definitivo) |
| RF10 | Consultar saldo por período | Retornar o saldo consolidado de cada dia de um período de até 31 dias |
| RF11 | Consultar composição do saldo | Listar os lançamentos que compõem o saldo de uma data |

### 2.3 Identidade e Acesso

| ID | Requisito | Critérios de aceite |
|----|-----------|---------------------|
| RF12 | Autenticação de usuários | Acesso às APIs somente com token válido emitido pelo provedor de identidade |
| RF13 | Autorização por perfil | Cada operação respeita a matriz de permissões do documento 01 |

## 3. Regras de negócio

| ID | Regra |
|----|-------|
| RN01 | Valor do lançamento deve ser maior que zero, com no máximo 2 casas decimais. Pode ser tipo Crédito oui Débito|
| RN02 | Descrição obrigatória, com até 200 caracteres |
| RN03 | Data de competência não pode ser futura |
| RN04 | Lançamentos são imutáveis: não podem ser alterados nem excluídos |
| RN05 | Não é permitido registrar lançamento em dia fechado |
| RN06 | Um lançamento só pode ser estornado se seu dia estiver aberto |
| RN07 | Um lançamento só pode ser estornado uma vez; um estorno não pode ser revertido |
| RN08 | Erros em dias fechados são corrigidos por ajuste, registrado na data corrente e vinculado ao lançamento original |
| RN09 | Só é possível fechar datas anteriores à data corrente. Assim, a data corrente está sempre aberta para receber ajustes |
| RN10 | O fechamento será cumulativo: fechar a data D fecha também todas as datas anteriores ainda abertas |
| RN11 | Uma data fechada não pode ser reaberta |
| RN12 | Resultado do dia = (total de créditos − total de débitos da data) |
| RN13 | Saldo acumulado = (saldo acumulado da data anterior + resultado do dia) |
| RN14 | Saldo inicial do caixa será registrado como um lançamento de crédito com a descrição "Saldo de abertura" |
| RN15 | Uma data sem lançamentos tem resultado zero e mantém o saldo acumulado da data anterior |
| RN16 | O saldo de uma data fechada é definitivo e o de uma data aberta é provisório |
| RN17 | A mesma requisição de registro, enviada mais de uma vez com a mesma chave de idempotência, gera um único lançamento |

## 4. Requisitos não funcionais

| ID | Categoria | Requisito | Métrica / meta | Como verificar |
|----|-----------|-----------|----------------|----------------|
| RNF01 | Disponibilidade | O serviço de lançamentos não deve ficar indisponível se o consolidado cair | Nenhuma dependência síncrona de Lançamentos para Consolidado | Teste com o consolidado desligado: lançamentos precisam continuar sendo aceitos |
| RNF02 | Desempenho | Suportar o pico de consultas ao consolidado  | 50 requisições/seg sustentadas | Teste de carga (utilizando k6) com 60 requisições/seg durante 5 minutos |
| RNF03 | Confiabilidade | Perda máxima de requisições no pico | Máximo de 5% de falhas: meta de projeto abaixo de 1% | Taxa de erro no teste de carga |
| RNF04 | Desempenho | Latência da consulta de saldo | p95 < 200 ms | Teste de carga |
| RNF05 | Desempenho | Latência do registro de lançamento | p95 < 300 ms | Teste de carga |
| RNF06 | Consistência | Tempo para o saldo refletir um novo lançamento | p95 < 5 s em operação normal | Métrica de atraso entre registro e atualização do saldo |
| RNF07 | Durabilidade | Nenhum lançamento aceito pode ser perdido, nem deixar de ser consolidado | RPO = 0 para lançamentos | Outbox transacional e mensageria com entrega garantida; testes de integração |
| RNF08 | Recuperação | Retomada do consolidado após falha | Processar os eventos acumulados ao voltar, sem intervenção manual | Teste derrubando e religando o consolidado |
| RNF09 | Integridade | Eventos duplicados não alteram o saldo | Processamento idempotente | Teste de reentrega do mesmo evento |
| RNF10 | Escalabilidade | Serviços sem estado, escaláveis horizontalmente | Aumento de réplicas sem mudança de código | Execução com múltiplas réplicas |
| RNF11 | Segurança | Autenticação e autorização em todas as APIs | OAuth 2.0 / OIDC com JWT e controle por perfil | Testes de acesso negado por perfil |
| RNF12 | Segurança | Comunicação protegida | TLS em todo tráfego externo | Configuração do gateway |
| RNF13 | Segurança | Proteção contra abuso | Rate limiting por cliente no gateway | Teste excedendo o limite (HTTP 429) |
| RNF14 | Observabilidade | Rastreabilidade das operações | Logs estruturados, métricas e traces distribuídos com identificador de correlação | Painéis e traces disponíveis localmente |
| RNF15 | Observabilidade | Alertas operacionais | Alertas para fila acumulada, mensagens em DLQ e taxa de erro | Regras de alerta configuradas |
| RNF16 | Auditabilidade | Registro de autoria das operações | Usuário e data/hora em todo lançamento, estorno, ajuste e fechamento | Testes de domínio |
| RNF17 | Manutenibilidade | Qualidade do código | Cobertura de testes de domínio ≥ 80% | Relatório de cobertura |
| RNF18 | Portabilidade | Execução local e em nuvem | Todos os componentes em containers | Execução com docker compose |

## 5. Interpretação do requisito de perda de requisições

O desafio limita a perda a 5% das requisições ao consolidado em dias de pico. Para fins de projeto:

- **Perda** é toda requisição que não recebe resposta de sucesso: erros 5xx, timeouts e conexões recusadas.
- Respostas 4xx (dados inválidos, acesso negado) **não** contam como perda, pois indicam requisição incorreta.
- A meta é **abaixo de 1%**, com margem em relação ao limite do desafio.

A estratégia para atingir a meta será descrita no documento de arquitetura.

## 6. Rastreabilidade

| Requisito do desafio | Onde é atendido |
|----------------------|-----------------|
| Serviço de controle de lançamentos | RF01–RF07, RN01–RN11 |
| Serviço do consolidado diário | RF08–RF11, RN12–RN16 |
| Lançamentos disponível sem o consolidado | RNF01, RNF07, RNF08 |
| 50 requisições/seg com no máximo 5% de perda | RNF02, RNF03, RNF04 |