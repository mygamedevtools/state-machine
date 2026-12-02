---
sidebar_position: 1
---

# Introdução

**My State Machine** é um pacote para Unity de **máquinas de estados determinísticas**. Você as cria no editor de máquinas de estados do **Graph Toolkit** do Unity, e um runtime pequeno e sem alocações as executa, **um tick por passo fixo**.

Um estado simula em `OnTick`, uma vez por passo fixo, e apresenta em `OnFrame`, uma vez por frame renderizado: o jogo se comporta igual em qualquer frame rate, e continua fluido em todos eles.

No máximo uma transição dispara por passo, as interrupções de Any State vêm primeiro, e um estado pode sair quando diz que terminou. O fallback `Always` de Entry é verificado por último, seja qual for a ordem em que foi desenhado. Nada disso depende da ordem de execução de scripts nem do frame rate.

A autoria fica com o Graph Toolkit. Os designers veem os estados, as condições e o Blackboard do próprio toolkit; este pacote adiciona apenas o que o toolkit deixa de fora: um runtime, um importador, **Entry**, **Any State** e **Exit**, as condições **Always** e **When Done**, e as regras que decidem qual transição dispara, submáquinas incluídas.

## Principais Funcionalidades {/* #key-features */}

* **Criado no Graph Toolkit**: Nenhum editor paralelo e nenhum segundo modelo de grafo. Estados, condições, opções e o Blackboard são os do próprio toolkit.
* **Um Asset Compartilhado, Um Pequeno Runner Por Máquina**: Mil máquinas custam 0,13 ms por tick e não alocam nada.
* **Simulação e Apresentação, Separadas**: `OnTick` simula em passos fixos; `OnFrame` anima e suaviza a cada frame, marcado com o último passo simulado.
* **Submáquinas**: Os subgraph states do Graph Toolkit, com Entry, Any State e saídas próprios. Uma transição desenhada uma vez na caixa vale para todo estado dentro dela, e um Entry customizado roda código quando a submáquina é entrada, faz tick e é deixada.
* **Primeiro Peek, Depois Consume**: `Evaluate` testa, `OnTaken` consome, então o input é gasto exatamente quando causa uma transição.
* **Valores de Contexto**: Leituras simples como "está atacando" ou "vida" viram variáveis do Blackboard ligadas a getters, sem uma classe de condição para cada uma.
* **Um Driver Que Se Instala Sozinho**: As máquinas fazem tick logo depois do `FixedUpdate` dos scripts e antes da física, e apresentam logo depois do `Update` dos scripts, tudo a partir de um único loop.
* **Diagnósticos Que Dão Nome Ao Problema**: Marcadores no grafo para tudo o que o importador ignoraria, todo erro no console quando um grafo é salvo ou atualizado, e um aviso que nomeia as duas transições quando duas delas se sobrepõem.
* **Autoria Por Código**: Adicione submáquinas, mova estados para dentro de uma mantendo o que o grafo faz, e valide um grafo a partir de um teste.
* **Destaque ao Vivo**: No modo de jogo, o grafo do objeto selecionado marca o seu estado ativo e o progresso dele, a transição que acabou de ser tomada e onde ele acabou de estar, e acompanha o estado ativo pelo canvas.
* **Funciona Com o fixed-input, Sem Depender Dele**: Quando o [fixed-input](https://fixed-input.mygamedevtools.com) está instalado, os ticks vêm automaticamente do relógio dele.

## Instalação {/* #installation */}

Para começar a usar o My State Machine, você pode instalá-lo de duas maneiras:

* [Instalar pelo Git](./getting-started/installation.mdx#git)
* [Instalar por Tarball](./getting-started/installation.mdx#tarball)

Ele precisa do Unity `6000.7` ou mais recente, por causa da API de máquinas de estados do Graph Toolkit, e de nenhum outro pacote.

## Início Rápido {/* #quick-start */}

Um **estado de runtime** diz o que um estado faz: ele simula em passos fixos e apresenta a cada frame:

```cs
using MyGameDevTools.StateMachine;
// [...]

[Serializable]
public sealed class Dashing : RuntimeState<CharacterContext>
{
    public override void OnTick(CharacterContext c, in StateInfo info) => c.Dash.Step(info.TicksInState);
    public override void OnFrame(CharacterContext c, in StateInfo info) => c.Presenter.Play("Dash", info);
}
```

Uma **condição de runtime** diz o que uma transição testa. Ela faz peek enquanto é testada e só consome quando a sua transição realmente dispara:

```cs
[Serializable]
public sealed class AttackPressed : RuntimeCondition<CharacterContext>
{
    public override bool Evaluate(CharacterContext c, in StateInfo info) => c.Input.Attack.Peek(info.Tick);
    public override void OnTaken(CharacterContext c, in StateInfo info) => c.Input.Attack.TryConsume(info.Tick);
}
```

Assim, duas transições podem testar o mesmo aperto sem que uma o tire da outra.

Você desenha os estados e as transições em um grafo. O importador compila o grafo em um `StateMachineAsset`, e cada objeto que o usa o percorre por conta própria: um asset compartilhado, um pequeno runner por objeto, um único loop para todos eles.

```mermaid
flowchart LR
    G["Grafo<br/>(.charfsm)"] -->|importado| A[(StateMachineAsset)]
    A --> R1[Runner: Jogador]
    A --> R2[Runner: Inimigo 1]
    A --> R3[Runner: Inimigo 2]
    D[StateMachineDriver] -.->|uma passada por passo fixo| R1 & R2 & R3
```

:::info
Continue com o [Guia Básico](./getting-started/basic-usage.md) para montar uma máquina do zero, ou leia [O Contrato](./advanced-usage/the-contract.md) para as seis regras que todo estado e toda condição seguem.
:::
