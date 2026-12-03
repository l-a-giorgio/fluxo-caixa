# 01 — Domínios Funcionais e Capacidades de Negócio

## 1. Contexto do negócio

O comerciante precisa saber, a qualquer momento, quanto dinheiro tem e como chegou a esse valor. Sem um controle confiável das entradas e saídas, erros de registro passam despercebidos, o saldo perde credibilidade e as decisões são tomadas sem base verídica.

A solução irá registrar cada movimentação financeira de forma confiável e auditável e entregará o **saldo diário consolidado**, com rastreabilidade de cada valor que o compõe.

## 2. Atores

| Ator | Descrição | Interação com o sistema |
|------|-----------|-------------------------|
| Lançador | Pessoa responsável pelo registro das movimentações do caixa | Registra lançamentos; consulta lançamentos e saldos |
| Consolidador | Pessoa responsável pela conferência e encerramento do caixa diário | Estorna lançamentos em dia aberto; fecha o dia; consulta lançamentos e saldos |
| Administrador | Pessoa responsável pela gestão de acessos | Gerencia usuários e perfis; não opera movimentações financeiras |
| Auditor | Pessoa que verifica as movimentações | Consulta lançamentos, saldos e composição do saldo (somente leitura) |


## 3. Capacidades de negócio

### 3.1 Capacidades explícitas
| Capacidade | Descrição |
|------------|-----------|
| Registrar lançamento | Registrar uma movimentação de crédito (entrada) ou débito (saída) com valor, data e descrição |
| Calcular saldo diário | Consolidar os lançamentos de cada dia em resultado do dia e saldo acumulado |
| Consultar saldo diário consolidado | Disponibilizar o saldo consolidado de um dia ou período |

### 3.2 Capacidades refinadas

| Capacidade | Descrição | Justificativa |
|------------|-----------|---------------|
| Estornar lançamento | Anular um lançamento por meio de um novo lançamento de sinal contrário, vinculado ao original | Erros de registro acontecem; em sistemas financeiros, o registro original nunca é alterado nem excluído, para preservar a trilha de auditoria |
| Fechar o dia | Encerrar o caixa de um dia, tornando seus lançamentos e saldo definitivos | Dá segurança ao saldo informado: depois de conferido e fechado, o dia não muda mais |
| Registrar ajuste | Corrigir, no dia corrente, um erro identificado em dia já fechado, com referência ao lançamento original | Permite corrigir erros sem reabrir dias fechados nem recalcular saldos passados |
| Consultar lançamentos | Listar os lançamentos de um dia ou período | O comerciante precisa conferir as movimentações |
| Consultar composição do saldo | Exibir os lançamentos que formam o saldo de um dia | Rastreabilidade: saber de onde veio cada valor |
| Gerenciar usuários e perfis | Cadastrar usuários e atribuir perfis de acesso | Necessário para aplicar a segregação de funções |
| Auditar operações | Registrar quem fez cada operação e quando | Responsabilização e conformidade |

## 4. Domínios funcionais

| Domínio | Tipo | Capacidades | Dono dos dados |
|---------|------|-------------|----------------|
| Lançamentos | Principal | Registrar lançamento; Estornar lançamento; Registrar ajuste; Consultar lançamentos; Fechar o dia; Auditar operações | Lançamento; Estorno; Ajuste; Situação do dia |
| Consolidado | Principal | Calcular saldo diário; Consultar saldo diário consolidado; Consultar composição do saldo | Saldo diário (resultado do dia e saldo acumulado) |
| Identidade e Acesso | Genérico | Gerenciar usuários e perfis; Autenticar | Usuário; Perfil; Permissões |

### 4.1 Justificativa da classificação

- **Lançamentos (Principal):** é o livro-caixa do comerciante. A confiabilidade do registro é a base de todo o valor entregue.
- **Consolidado (Principal):** é a informação que o comerciante efetivamente quer ver para tomar decisões.
- **Identidade e Acesso (Genérico):** autenticação e gestão de perfis são problemas comuns a qualquer sistema e já resolvidos pelo mercado. Desenvolver uma solução própria aumentaria custo e risco de segurança. Será utilizada uma solução pronta (ver documento de arquitetura).

A auditoria pertence ao domínio de **Lançamentos**: como os lançamentos são imutáveis e cada operação registra o usuário responsável e o momento, a sequência de registros constitui a trilha de auditoria.

### 4.2 Matriz de permissões (segregação de funções)

| Ação | Lançador | Consolidador | Administrador | Auditor |
|------|:--------:|:------------:|:-------------:|:-------:|
| Registrar lançamento | ✅ | ❌ | ❌ | ❌ |
| Estornar lançamento (dia aberto) | ✅ | ✅ | ❌ | ❌ |
| Registrar ajuste | ❌ | ✅ | ❌ | ❌ |
| Consultar lançamentos / extrato | ✅ | ✅ | ❌ | ✅ |
| Consultar saldo consolidado | ✅ | ✅ | ❌ | ✅ |
| Consultar composição do saldo | ✅ | ✅ | ❌ | ✅ |
| Fechar o dia | ❌ | ✅ | ❌ | ❌ |
| Gerenciar usuários e perfis | ❌ | ❌ | ✅ | ❌ |

Princípios aplicados:
- **Quem lança não fecha o dia:** o fechamento é uma conferência independente do registro.
- **Ajuste é exclusivo do Consolidador:** corrigir um dia fechado exige responsabilidade sobre o fechamento.
- **O Administrador não opera valores:** gerencia acessos, mas não movimenta nem consulta dados financeiros.

## 5. Glossário

| Termo | Definição |
|-------|-----------|
| Lançamento | Registro imutável de uma movimentação financeira, com tipo, valor, data de competência, descrição, usuário e data/hora de registro |
| Crédito | Lançamento de entrada de dinheiro no caixa |
| Débito | Lançamento de saída de dinheiro do caixa |
| Estorno | Lançamento de sinal contrário que anula integralmente um lançamento de um dia ainda aberto, mantendo vínculo com o original |
| Ajuste | Lançamento registrado no dia corrente para corrigir um erro de um dia já fechado, mantendo vínculo com o lançamento original |
| Data de competência | Dia ao qual o lançamento pertence, considerando o fuso horário America/Sao_Paulo |
| Dia aberto | Dia que ainda aceita lançamentos, estornos e ajustes |
| Dia fechado | Dia encerrado pelo Consolidador; seus lançamentos e saldo são definitivos e não aceitam alterações |
| Fechamento do dia | Ato de encerrar um dia, tornando-o fechado |
| Resultado do dia | Total de créditos menos total de débitos de um dia |
| Saldo acumulado | Saldo acumulado do dia anterior somado ao resultado do dia |
| Saldo diário consolidado | Conjunto de informações de um dia: total de créditos, total de débitos, resultado do dia e saldo acumulado |

## 6. Fronteiras e relacionamento entre domínios

### 6.1 Princípios

1. **O domínio é dono exclusivo dos seus dados** e possui seu próprio armazenamento. Nenhum domínio acessa o banco de dados de outro.
2. **A integração entre Lançamentos e Consolidado é assíncrona** Lançamentos publica eventos e não precisa conhecer seus consumidores.
3. **Lançamentos não depende de Consolidado .** Permanece disponível mesmo que o consolidado esteja indisponível.
4. **Consolidado tem sua própria projeção** dos dados de que precisa, construída a partir dos eventos.

### 6.2 Eventos de domínio

| Evento | Produtor | Consumidor | Propósito |
|--------|----------|------------|-----------|
| LancamentoRegistrado | Lançamentos | Consolidado | Atualizar o saldo do dia de competência (inclui ajustes) |
| LancamentoEstornado | Lançamentos | Consolidado | Reverter o efeito do lançamento original no saldo |
| DiaFechado | Lançamentos | Consolidado | Marcar o saldo do dia como definitivo |

### 6.3 Mapa de contexto

```mermaid
flowchart LR
    IA[Identidade e Acesso<br/>Genérico]
    L[Lançamentos<br/>Core]
    C[Consolidado<br/>Core]

    IA -- autenticação e perfis --> L
    IA -- autenticação e perfis --> C
    L -- "eventos: LancamentoRegistrado,<br/>LancamentoEstornado, DiaFechado" --> C
```

### 6.4 O fechamento do dia pertence a Lançamentos

O fechamento impede novos lançamentos em um dia encerrado. Se pertencesse ao Consolidado, o serviço de Lançamentos precisaria consultá-lo a cada novo registro, criando dependência síncrona e violando o requisito de disponibilidade. Mantendo o fechamento em Lançamentos (o dono do livro-caixa), a validação é local e o Consolidado apenas reage ao evento `DiaFechado`.

### 6.5 O fechamento evita o recálculo em cascata

Um lançamento retroativo alteraria o saldo acumulado do seu dia e de todos os dias seguintes. Como dias fechados não aceitam lançamentos, e correções posteriores entram como ajuste no dia corrente, o recálculo em cascata fica restrito aos dias ainda abertos.

### 6.6 Trade-off aceitável: consistência eventual

Por ser atualizado por eventos, o saldo consolidado pode levar alguns segundos para refletir um novo lançamento. O atraso é aceitável para o uso de consulta de saldo e é o preço da independência de disponibilidade entre os domínios. O saldo de um dia fechado é definitivo e consistente.

## 7. Fora do escopo e evoluções futuras

| Item | Descrição |
|------|-----------|
| Multi-tenant | Atender vários comerciantes na mesma plataforma, com isolamento de dados por comerciante |
| Reabertura de dia fechado | Permitir reabrir um dia, com aprovação e trilha de auditoria |
| Categorias de lançamento | Classificar lançamentos (vendas, fornecedores, aluguel) para relatórios gerenciais |
| Múltiplas moedas | Suporte a lançamentos em moedas diferentes |
| Integração com PDV/ERP | Recebimento automático de lançamentos de sistemas externos |
| Conciliação bancária | Confrontar o saldo do caixa com extratos bancários |