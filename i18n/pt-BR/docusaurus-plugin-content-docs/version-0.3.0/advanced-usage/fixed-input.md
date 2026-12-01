---
sidebar_position: 7
description: Use intenções do fixed-input em condições, com um único relógio para os dois pacotes.
---

# Com o fixed-input

Este pacote não depende do [fixed-input](https://fixed-input.mygamedevtools.com), mas os dois foram feitos um para o outro. O fixed-input dá a um aperto um passo fixo em que ele deve ser consumido; este pacote dá a esse passo uma máquina de estados para consumi-lo.

Quando o fixed-input está instalado, um assembly extra, `MyGameDevTools.StateMachine.FixedInput`, é compilado automaticamente e aponta o relógio do driver para `MyFixedTick`. Então `info.Tick` é o mesmo passo com que o fixed-input marcou as intenções, e nada mais é necessário.

## Uma condição de aperto {/* #a-press-condition */}

`Evaluate` faz peek de uma intenção, `OnTaken` a consome:

```cs
[Serializable]
public sealed class AttackPressed : RuntimeCondition<CharacterContext>
{
    [SerializeField] uint _window;

    public AttackPressed(uint window) => _window = window;

    public override bool Evaluate(CharacterContext c, in StateInfo info) => c.Input.Attack.Peek(info.Tick, _window);
    public override void OnTaken(CharacterContext c, in StateInfo info) => c.Input.Attack.TryConsume(info.Tick, _window);
}
```

Essa é a [regra 2](./the-contract.md#2-evaluate-peeks-ontaken-consumes) do contrato deste pacote, e é para isso que a separação entre peek e consume do fixed-input foi feita. A janela é a janela de buffering por leitura do fixed-input, então o mesmo aperto pode ser exato no frame para uma transição e tolerante para outra. Exponha-a como o valor da condição, do jeito que o exemplo faz:

```cs
[Serializable, Condition("Attack Pressed")]
class AttackPressedCondition : Condition<int>, IConditionBuilder<CharacterContext>
{
    public override string Tooltip => "An attack press, usable for this many fixed steps after it was made.";

    public RuntimeCondition<CharacterContext> Build() => new AttackPressed((uint)Math.Max(0, Value));
}
```

## A superfície de input é do contexto {/* #the-input-surface-is-the-contexts */}

Uma máquina é um **reader** nos termos do fixed-input: ela age sobre a superfície de input e não lê mais nada. Então o contexto guarda a superfície, e as condições a leem de lá:

```cs
public sealed class CharacterContext
{
    public readonly CharacterInput Input;   // a superfície de input

    public CharacterContext(GameObject go) => Input = go.GetComponent<CharacterInput>();
}
```

Todo writer, um teclado ou um agente scriptado, preenche a mesma superfície, e o grafo não consegue dizer qual deles está ativo. Veja a [superfície de input](https://fixed-input.mygamedevtools.com/docs/advanced-usage/input-surface) do fixed-input.

:::tip
Máquinas afetam umas às outras através de estado que os seus grafos leem, não através de input. Um aperto é intenção do jogador; um golpe que uma máquina acerta em outra é um fato no contexto da outra, que espera até ser tomado.
:::

## Por que os passos se alinham {/* #why-the-steps-line-up */}

O tick do fixed-input avança no **fim** da fase fixa, e o driver roda no **meio** dela, logo depois do `FixedUpdate` dos scripts. Então, enquanto uma máquina faz o tick, `MyFixedTick.Current` é o passo sendo simulado:

| Writer roda em | Marca | Consumida por uma máquina em |
|---|---|---|
| `FixedUpdate` | `T`, o passo dentro do qual está | passo `T`, mais adiante na mesma fase |
| `Update` | `T + 1`, porque o passo `T` já fechou | passo `T + 1` |

As duas posições são corretas sem que uma precise saber da outra, e nenhuma precisa de uma ordem de execução de scripts: o driver sempre roda depois do `FixedUpdate` de todo script.

## Um relógio próprio {/* #a-clock-of-your-own */}

A integração instala o relógio do fixed-input na inicialização, e só quando nenhum relógio customizado está em uso ainda. Um relógio que o próprio projeto define sempre vence, qualquer que rode primeiro. Mas para rodar os dois pacotes a partir de um tick de netcode, aponte o **fixed-input** para ele, com `MyFixedTick.Source`, e este pacote acompanha, porque o seu relógio lê `MyFixedTick.Current`. Veja as [fontes de tick](https://fixed-input.mygamedevtools.com/docs/advanced-usage/tick-sources) do fixed-input.
