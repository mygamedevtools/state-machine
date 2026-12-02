---
sidebar_position: 1
description: As seis regras que todo estado e toda condição seguem, e o que quebra sem cada uma.
---

# O Contrato

Seis regras. Cada uma é curta, e cada uma sustenta algo importante.

## 1. Estados e condições de runtime guardam apenas configuração {/* #1-runtime-states-and-conditions-hold-configuration-only */}

Dados por objeto vivem no contexto.

Uma instância de cada é construída por nó do grafo e compartilhada por todo objeto que o roda. Um campo em um estado de runtime é uma configuração, como uma velocidade ou um dano, lida das opções do nó quando o grafo foi importado:

```cs
[Serializable]
public sealed class Dashing : RuntimeState<CharacterContext>
{
    [SerializeField] float _speed;               // configuração: a mesma para todos

    public Dashing(float speed) => _speed = speed;

    public override void OnTick(CharacterContext c, in StateInfo info) =>
        c.Dash.Step(_speed, info.TicksInState);  // progresso: no contexto deste personagem
}
```

*Quebre-a e* o progresso do dash de um personagem aparece em todo personagem que roda o mesmo grafo.

## 2. `Evaluate` faz peek. `OnTaken` consome {/* #2-evaluate-peeks-ontaken-consumes */}

`Evaluate` não pode mudar nada. `OnTaken` roda apenas nas condições que eram verdadeiras na regra que disparou, que é o único lugar para consumir input.

```cs
public override bool Evaluate(CharacterContext c, in StateInfo info) => c.Input.Attack.Peek(info.Tick);
public override void OnTaken(CharacterContext c, in StateInfo info) => c.Input.Attack.TryConsume(info.Tick);
```

*Quebre-a e* considere duas transições saindo de `Attacking`: ataque mais uma janela de timing, e depois ataque sozinho. Fora da janela, uma condição que consumisse enquanto só está testando comeria o aperto sempre que a sua própria segunda cláusula falhasse, e a segunda transição nunca o veria. Os [diagnósticos de sobreposição](./diagnostics.md#at-runtime) também reavaliam condições, então um `Evaluate` que consome gastaria input em uma regra que nunca disparou.

## 3. Simule no `OnTick`, medindo em ticks {/* #3-simulate-in-ontick-measured-in-ticks */}

`OnFrame` é só apresentação. Durações vêm de `info.TicksInState`, não de `Time.deltaTime`.

*Quebre-a e* o comportamento depende do frame rate. Um dash que avança no `OnFrame` percorre uma distância diferente a 30 e a 144 frames por segundo, e a transição que o encerra dispara em um passo diferente.

:::tip
`OnFrame` é o lugar para interpolar um visual entre passos, ou para tocar o animation clip do estado ativo. Ele roda a cada frame renderizado, marcado com o último passo simulado, então consegue ler onde a simulação está sem alterá-la. Veja [Simulação e Apresentação](./simulation-and-presentation.md).
:::

## 4. Mude de estado pelo grafo, nunca de dentro de um callback {/* #4-change-state-through-the-graph-never-from-inside-a-callback */}

Um estado termina mudando algo que uma condição lê, como uma flag no contexto, e a transição do próximo tick faz o resto.

```cs
public override void OnTick(CharacterContext c, in StateInfo info)
{
    if (c.Dash.Step(_speed, info.TicksInState))
        c.Dash.Finished = true;   // uma condição lê isto; o grafo decide para onde ir
}
```

*Quebre-a e* a máquina lança uma exceção: iniciar, fazer o tick ou parar uma máquina a partir de um dos seus próprios callbacks é recusado, porque nada conseguiria dizer qual estado está ativo no meio do caminho.

```
'Character' was started, ticked or stopped from inside one of its own callbacks.
Change state through conditions, and leave driving the machine to its owner.
```

## 5. Quando regras irmãs passam juntas, a ordem de criação decide {/* #5-when-sibling-rules-pass-together-creation-order-decides */}

A `Always` de Entry e as rotas de saída simples de uma submáquina são os únicos padrões.

Quando duas regras saindo do mesmo estado passam, a que foi criada primeiro vence, e o grafo não mostra essa ordem em lugar nenhum. Tudo bem quando qualquer um dos resultados é aceitável, como dois apertos caindo no mesmo passo. Quando uma delas precisa vencer, torne as condições mutuamente exclusivas. A `Always` de Entry é diferente: ela é verificada por último, em qualquer ordem que tenha sido desenhada. Assim como a rota de saída simples de uma submáquina, só Exited Via, que é verificada depois das rotas que testam mais.

*Quebre-a e* uma transição que você queria que vencesse pode perder para uma que por acaso foi desenhada antes. O editor e os builds de desenvolvimento dão nome às duas, uma vez por par:

```
[StateMachine] 'Character' on 'Player': 'Attacking → Combo' and 'Attacking → Moving' both passed at tick
4120. Took 'Attacking → Combo' (created first).
```

## 6. Todo objeto que `Build()` retorna é `[Serializable]`, e construído só a partir das opções {/* #6-every-object-build-returns-is-serializable-and-built-from-options-alone */}

O asset compilado guarda estados e condições de runtime com `[SerializeReference]`, então ele mantém apenas o que o Unity consegue serializar, e `Build()` roda no importador, onde as únicas entradas são as opções do nó e o seu valor.

*Quebre-a e* a importação falha com um erro que dá nome ao estado, porque o asset compilado não consegue guardar um objeto que o Unity não consegue serializar.

```
Dashing, built by 'Dashing', isn't [Serializable], so the compiled asset can't store it. Mark the class [Serializable].
```
