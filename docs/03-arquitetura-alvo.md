# 03 — Arquitetura Alvo

Este documento descreve a arquitetura da solução, as decisões tomadas e suas justificativas. Ele parte dos domínios definidos em [01](01-dominios-e-capacidades.md) e dos requisitos de [02](02-requisitos.md).

## 1. Estilo arquitetural

**Decisão:** dois microsserviços alinhados aos domínios core (Lançamentos e Consolidado), integrados por eventos assíncronos, com um provedor de identidade externo.

| Alternativa | Avaliação |
|-------------|-----------|
| Monolito | Mais simples de construir e operar, mas uma falha ou um pico no consolidado afetaria o registro de lançamentos, violando o RNF01. Também impede escalar a leitura de saldos de forma independente |
| Monolito modular | Boa organização interna, mas mantém o mesmo processo e o mesmo ponto de falha |
| **Microsserviços orientados a eventos** | **Escolhido.** Isola falhas entre os domínios, permite escalar cada serviço conforme sua carga e reflete a fronteira de propriedade dos dados |
| Serverless | Atenderia a escala, mas o cold start prejudica a latência das consultas no pico, e a dependência de um provedor específico dificulta a execução local exigida pelo desafio |

A quantidade de serviços é proposital: são **dois**, um por domínio core. Dividir mais aumentaria a complexidade operacional sem benefício para o problema.

## 2. Diagrama de contexto (C4 — nível 1)

```mermaid
flowchart TB
    U[Usuários<br/>Lançador, Consolidador, Auditor, Administrador]
    EXT[Sistemas externos<br/>PDV / ERP — evolução futura]
    FC[Sistema de Fluxo de Caixa]
    IDP[Provedor de Identidade<br/>OIDC]

    U -- registra lançamentos e consulta saldos --> FC
    EXT -. integração .-> FC
    U -- autentica --> IDP
    FC -- valida tokens --> IDP
```

## 3. Diagrama de containers (C4 — nível 2)

```mermaid
flowchart LR
    CLI[Cliente<br/>web / app / integração]
    GW[API Gateway<br/>YARP<br/>roteamento, rate limiting, TLS]
    IDP[Keycloak<br/>OIDC / JWT]

    subgraph L[Domínio Lançamentos]
        LAPI[Lançamentos API<br/>.NET]
        LDB[(PostgreSQL<br/>lançamentos + outbox)]
    end

    MQ{{RabbitMQ<br/>eventos de domínio}}

    subgraph C[Domínio Consolidado]
        CW[Consolidado Worker<br/>.NET]
        CAPI[Consolidado API<br/>.NET]
        CDB[(PostgreSQL<br/>saldos diários)]
        CACHE[(Cache<br/>Redis)]
    end

    CLI --> GW
    CLI -. obtém token .-> IDP
    GW -- "/api/lancamentos, /api/fechamentos" --> LAPI
    GW -- "/api/saldos" --> CAPI
    LAPI --> LDB
    LAPI -- publica via outbox --> MQ
    
    MQ -- consome --> CW
    CW --> CDB
    CAPI --> CACHE
    CAPI --> CDB
```

| Container | Responsabilidade |
|-----------|------------------|
| API Gateway | Ponto único de entrada: roteamento, TLS, rate limiting e validação inicial do token |
| Lançamentos API | Registro, estorno, ajuste, consulta de lançamentos e fechamento do dia |
| Consolidado Worker | Consome eventos e mantém a projeção de saldos diários |
| Consolidado API | Consultas de saldo, de período e de composição do saldo |
| RabbitMQ | Transporte assíncrono e durável dos eventos de domínio |
| PostgreSQL (um por domínio) | Armazenamento de cada domínio; nenhum serviço acessa o banco do outro |
| Redis | Cache das consultas de saldo |
| Keycloak | Autenticação (OIDC) e emissão de tokens JWT com os perfis do usuário |

O Consolidado foi separado em **Worker** (escrita) e **API** (leitura) para que o processamento de eventos e o pico de consultas escalem de forma independente (CQRS).

## 4. Organização interna dos serviços

Cada serviço segue camadas com dependência apontando para o domínio:

| Camada | Conteúdo |
|--------|----------|
| Api / Worker | Endpoints HTTP ou consumidores de eventos, autenticação e validação de entrada |
| Domain | Entidades, regras de negócio (RN01–RN17) e exceções de domínio, sem dependência de infraestrutura |
| Infrastructure | Persistência (EF Core), mensageria e integrações |
| Contracts | Contratos dos eventos, compartilhados entre os serviços |

## 5. Fluxos principais

### 5.1 Registrar lançamento

```mermaid
sequenceDiagram
    participant C as Cliente
    participant L as Lançamentos API
    participant DB as PostgreSQL (Lançamentos)
    participant MQ as Message Broker
    participant W as Consolidado Worker

    C->>L: POST /lancamentos (com Idempotency-Key)
    L->>L: valida token, perfil e regras (conforme RN01–RN05)
    L->>DB: transação: grava lançamento + evento na outbox
    L-->>C: 201 Created
    Note over L,MQ: publicação assíncrona
    L->>MQ: publica LancamentoRegistrado (a partir do outbox)
    MQ->>W: entrega o evento
    W->>W: aplica idempotência e atualiza o saldo
```

o Usuário/Cliente recebe a confirmação assim que o lançamento é gravado, sem necessidade de esperar pelo consolidado. O evento e o lançamento são gravados na mesma transação, o que garante que nenhum lançamento aceito deixe de gerar evento (conforme RNF07).

### 5.2 Consolidado indisponível (RNF01)

```mermaid
sequenceDiagram
    participant C as Cliente
    participant L as Lançamentos API
    participant MQ as Message Broker
    participant W as Consolidado Worker

    Note over W: Worker fora do ar
    C->>L: POST /lancamentos
    L-->>C: 201 Created
    L->>MQ: publica evento
    Note over MQ: eventos acumulam na fila (até 7 dias)
    Note over W: Worker volta
    MQ->>W: entrega os eventos pendentes
    W->>W: processa e atualiza saldos
```

Se o Broker também estiver indisponível, os eventos permanecem no outbox e são publicados quando ele voltar, dessa forma o registro de lançamentos independe do consolidado.

### 5.3 Atualização do saldo

1. O Worker recebe o evento e verifica se ele já foi processado. Caso sim, ignora (RNF09).
2. Na mesma transação:
   - registra o lançamento na tabela de lançamentos;
   - aplica o efeito no saldo da data de competência, criando a linha da data se necessário;
   - soma o mesmo valor ao saldo acumulado das datas posteriores já existentes;
   - registra o evento como processado.
3. Como dias fechados não recebem lançamentos (RN05), o recálculo se limita às datas abertas.

### 5.4 Fechamento do dia

1. O Consolidador solicita o fechamento até a data D-1 (conforme RN09).
2. A Lançamentos API atualiza a data do último fechamento e envia `DiaFechado` (via outbox).
3. O Worker marca os saldos até D-1 como definitivos.

O registro de lançamento e o fechamento deverão usar controle de concorrência sobre a data do último fechamento, o que impede que um lançamento seja aceito em uma data que está sendo fechada no mesmo instante.

SELECT () FOR SHARE no PostgreSQL permite vários lançamentos simultâneos

SELECT () FOR UPDATE no PostgreSQL bloqueia registros enquanto a transação está acontecendo

## 6. Modelo de dados

### 6.1 Lançamentos

| Tabela | Campos principais |
|--------|-------------------|
| lancamento | id, tipo (crédito/débito), valor, data_competencia, descricao, natureza, lancamento_referencia_id, usuario, criado_em, idempotency_key (único) |
| controle_fechamento | data_ultimo_fechamento, fechado_por, fechado_em, versao |
| outbox (definir nome) | mensagens a publicar (campos a serem definidos) |

A situação de qualquer data é derivada de uma única informação: a data é fechada se for menor ou igual à data do último fechamento, já que o fechamento é cumulativo (RN10).

### 6.2 Consolidado

| Tabela | Campos principais |
|--------|-------------------|
| saldo_diario | data (PK), total_creditos, total_debitos, resultado_dia, saldo_acumulado, definitivo, atualizado_em |
| lancamento_consolidado | lancamento_id (PK), data_competencia, tipo, valor, descricao, natureza |
| mensagem_processada | mensagem_id (PK), processada_em |

A consulta de uma data sem linha própria retorna resultado zero e o saldo acumulado da data anterior mais próxima (RN15).

## 7. Estratégias para os requisitos não funcionais

| Requisito | Estratégia |
|-----------|------------|
| Disponibilidade independente (RNF01) | Comunicação apenas por eventos; outbox; filas duráveis |
| 50 requisições/seg com perda < 5% (RNF02, RNF03) | Saldo pré-calculado (consulta por PK); cache das consultas (redis??); API sem estado com múltiplas réplicas; rate limiting |
| Latência (RNF04, RNF05) | Leitura por PK e cache no consolidado; gravação local e publicação assíncrona em lançamentos |
| Durabilidade (RNF07) | Transação única para lançamento e evento; filas e mensagens persistentes; confirmação (ack) somente após a gravação |
| Recuperação (RNF08) | Retentativas com backoff exponencial; fila de mensagens mortas (DLQ) para mensagens que falham repetidamente, com alerta |
| Idempotência (RNF09, RN17) | Chave de idempotência na API de registro; tabela de mensagens processadas no Worker |
| Escalabilidade (RNF10) | Serviços sem estado; escala horizontal por réplicas; o Worker escala pelo tamanho da fila |

## 8. Segurança

| Aspecto | Solução |
|---------|---------|
| Autenticação | OAuth 2.0 / OpenID Connect com Keycloak; tokens JWT de curta duração |
| Autorização | Perfis (Lançador, Consolidador, Auditor, Administrador) no token, aplicados por políticas em cada endpoint conforme a matriz do documento 01 |
| Transporte | TLS no gateway; em produção, mTLS entre serviços (service mesh) |
| Rate limiting no gateway; validação e limites de tamanho das entradas |
| Segredos | Variáveis de ambiente localmente; gerenciador de segredos em nuvem |
| Dados | Criptografia em repouso nos bancos gerenciados; nenhum dado pessoal além da identificação do usuário |
| Auditoria | Usuário e data/hora em todas as operações; lançamentos imutáveis |

## 9. Observabilidade

| Pilar | Solução |
|-------|---------|
| Logs | Estruturados (JSON), com identificador de correlação propagado da API ao Worker |
| Métricas | OpenTelemetry → Prometheus → Grafana: taxa de requisições, erros, latência, tamanho da fila, atraso de consolidação |
| Traces | OpenTelemetry → Jaeger: rastreamento do lançamento desde a API até a atualização do saldo |
| Health checks | Endpoints de liveness e readiness em cada serviço |
| Alertas | Fila acumulada, mensagens na DLQ, taxa de erro acima da meta, atraso de consolidação acima de 5 seg |

## 10. Tecnologias e justificativas

| Tecnologia | Uso | Justificativa |
|------------|-----|---------------|
| .NET 10 (C#) | Serviços | Versão LTS com alto desempenho; ecossistema maduro para APIs, workers e mensageria; domínio da equipe |
| PostgreSQL | Bancos | Transações ACID, essenciais para valores financeiros e para o outbox; open source; disponível como serviço gerenciado em todas as nuvens |
| RabbitMQ | Mensageria | Entrega garantida com confirmação, filas duráveis, DLQ e retentativas; simples de executar localmente; volume compatível com o problema |
| MassTransit (8.x, open source) | Abstração de mensageria | Outbox transacional integrado ao EF Core, retentativas e DLQ prontos; permite trocar o broker sem alterar o domínio |
| Entity Framework Core | Persistência | Produtividade, migrations e controle de concorrência otimista |
| Redis | Cache | Cache distribuído compartilhado entre as réplicas da API de consulta |
| Keycloak | Identidade | Domínio genérico: solução pronta, open source e baseada em padrões (OIDC), evitando desenvolver autenticação própria |
| YARP | API Gateway | Proxy reverso da Microsoft, configurável em .NET; rate limiting nativo do ASP.NET Core |
| OpenTelemetry | Observabilidade | Padrão aberto, independente de fornecedor |
| Docker / Docker Compose | Execução local | Ambiente completo com um comando |
| Kubernetes (EKS) | Produção | Escala horizontal, autorrecuperação e implantação sem indisponibilidade |
| xUnit + Testcontainers | Testes | Testes de unidade e de integração com dependências reais em containers |
| k6 | Teste de carga | Validação objetiva das metas de 50 requisições/seg e perda abaixo de 5% |

## 11. Implantação alvo (produção)

| Componente | Serviço gerenciado (AWS) |
|------------|--------------------------|
| Serviços .NET | Amazon EKS, com autoescala horizontal |
| PostgreSQL | Amazon RDS for PostgreSQL, Multi-AZ |
| RabbitMQ | Amazon MQ for RabbitMQ, em cluster |
| Redis | Amazon ElastiCache |
| Gateway / TLS | Application Load Balancer + gateway |
| Segredos | AWS Secrets Manager |

A redundância em múltiplas zonas de disponibilidade (bancos, broker e réplicas dos serviços) oferece failover automático em caso de falha de uma zona.

## 12. Arquitetura alvo × MVP implementado

| Item | Alvo | MVP implementado |
|------|------|------------------|
| Serviços de Lançamentos e Consolidado | ✅ | ✅ |
| Outbox, mensageria e consumidor idempotente | ✅ | ✅ |
| Testes de unidade e de integração | ✅ | ✅ |
| Docker Compose | ✅ | ✅ |
| API Gateway (YARP) | ✅ | Rate limiting aplicado diretamente nas APIs |
| Keycloak | ✅ | Autenticação JWT simplificada para ambiente local |
| Redis | ✅ | Cache em memória com expiração curta |
| Observabilidade completa | ✅ | Health checks e logs estruturados |
| Kubernetes | ✅ | Documentado |

## 13. Riscos e trade-offs

| Decisão | Benefício | Custo / risco | Mitigação |
|---------|-----------|---------------|-----------|
| Integração por eventos | Independência de disponibilidade | Consistência eventual do saldo | Meta de atualização em até 5 seg; saldo de dia fechado é definitivo |
| Dois serviços | Isolamento e escala independente | Mais componentes para operar | Quantidade mínima de serviços; containers e observabilidade |
| Projeção no consolidado | Consulta rápida no pico | Dados duplicados entre domínios e risco de divergência | A projeção é descartável: pode ser reconstruída a partir da fonte da verdade, republicando os eventos de um período (necessário limpar dados da tabela) |
| Fechamento cumulativo | Simplicidade e saldo acumulado confiável | Menos flexibilidade para fechar dias fora de ordem | Regra explícita (RN10) e possibilidade futura de reabertura controlada |