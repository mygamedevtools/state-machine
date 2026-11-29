---
sidebar_position: 3
description: OnTick simula uma vez por passo fixo; OnFrame apresenta uma vez por frame renderizado.
---

# Simulação e Apresentação

Um estado tem dois lugares para trabalhar, e eles rodam em ritmos diferentes:

| Callback | Roda | Para |
|---|---|---|
| `OnTick` | Uma vez por **passo fixo**, logo depois do `FixedUpdate` dos scripts e antes da física | Simulação: movimento, timers, golpes, tudo o que uma transição lê |
| `OnFrame` | Uma vez por **frame renderizado**, logo depois do `Update` dos scripts | Apresentação: animação, suavização visual, efeitos, UI |

Os dois pertencem ao estado ativo, e os dois são chamados pelo mesmo driver a partir do player loop, então continua não havendo um componente por máquina nem uma ordem de execução de scripts para acertar. Veja [O Driver e o Relógio](./driver-and-clock.md).

Transições só acontecem no passo fixo. `OnFrame` nunca muda de estado, ele mostra o estado em que a simulação está.

## Por que dois ritmos {/* #why-two-rates */}

A simulação roda em um ritmo fixo, 50 Hz por padrão, então ela se comporta igual em qualquer frame rate: um dash percorre a mesma distância, e uma janela de combo abre no mesmo passo, a 30 e a 144 frames por segundo. Essa é a [regra 3](./the-contract.md#3-simulate-in-ontick-measured-in-ticks) do contrato.

A tela não roda nesse ritmo. A 144 frames por segundo há cerca de três frames por passo fixo, e a 30 há frames com dois passos dentro. Um personagem desenhado apenas onde o último passo o deixou se move aos saltos. `OnFrame` roda a cada frame, então é ali que o visual alcança a simulação de forma suave.

```mermaid
flowchart LR
    subgraph Frame["Um frame renderizado"]
        direction LR
        F["Passos fixos<br/>(zero, um ou vários)<br/>transição, depois OnTick"] --> U["Update dos scripts"] --> P["OnFrame<br/>uma vez"]
    end
```

Um frame sem nenhum passo fixo, o que é comum em frame rates altos, também recebe o seu `OnFrame`.

## O que o OnFrame recebe {/* #what-onframe-receives */}

`OnFrame` recebe o mesmo `StateInfo` que todos os outros callbacks, marcado com o **último passo simulado**:

* `info.Tick` é o último passo fixo que rodou, então um presenter consegue saber quando um novo passo chegou.
* `info.EnteredTick` e `info.TicksInState` dizem há quanto tempo o estado ativo está rodando, em passos, então um efeito pode seguir a linha do tempo do próprio estado.

Ele só é chamado enquanto a máquina está rodando, e apenas para o estado ativo.

## O que vai no OnFrame {/* #what-belongs-in-onframe */}

* **Tocar a animação do estado.** Todos os estados do exemplo compartilham um `OnFrame` que toca o seu estado do Animator, e o reinicia quando o estado é reentrado.
* **Suavizar o visual entre passos.** O corpo simulado se move uma vez por passo; um filho visual é desenhado entre as duas últimas posições.
* **Efeitos que seguem o estado.** As caixas do exemplo tremem enquanto estão em **Struck** e espalham destroços enquanto estão em **Broken**, guiadas por `info.TicksInState`.
* **UI** que mostra o estado, um cooldown ou uma carga.

O que não vai: nada que uma condição leia, nada de que a física precise, nada que tenha que dar o mesmo resultado em um replay. Mover o corpo simulado, decrementar um timer ou acertar um golpe no `OnFrame` faz tudo isso depender do frame rate.

`OnFrame` também não pode controlar a máquina: iniciá-la, fazer o tick ou pará-la de dentro do `OnFrame` lança uma exceção, o mesmo que de qualquer outro callback ([regra 4](./the-contract.md#4-change-state-through-the-graph-never-from-inside-a-callback)).

## Um exemplo {/* #an-example */}

Do exemplo, simplificado. Todo estado da Ellen toca o seu estado do Animator no `OnFrame`:

```cs
[Serializable]
public abstract class EllenState : RuntimeState<EllenContext>
{
    [SerializeField] string _animatorState;

    protected EllenState(string animatorState) => _animatorState = animatorState;

    public override void OnFrame(EllenContext c, in StateInfo info) => c.Presenter.Present(_animatorState, info);
}
```

O presenter fica no contexto, porque ele guarda coisas por personagem: as duas últimas posições e o clip que está mostrando. Ele interpola o visual entre os dois últimos passos do corpo:

```cs
public void Present(string animatorState, in StateInfo info)
{
    if (info.Tick != _lastTick)                 // um novo passo chegou
    {
        _from = _to;
        _to = _body.position;
        _stepStartedAt = Time.time;
        _lastTick = info.Tick;
    }

    float alpha = Mathf.Clamp01((Time.time - _stepStartedAt) / Time.fixedDeltaTime);
    _visual.position = Vector3.Lerp(_from, _to, alpha);

    // Uma nova entrada, inclusive reentrar no mesmo estado, reinicia o clip.
    if (animatorState != _shownState || info.EnteredTick != _shownEnteredTick)
    {
        _animator.CrossFadeInFixedTime(animatorState, 0.08f);
        _shownState = animatorState;
        _shownEnteredTick = info.EnteredTick;
    }
}
```

`OnTick` move o corpo; `OnFrame` só o lê. O visual é desenhado até um passo atrás da simulação, que é o preço de um movimento suave a partir de um corpo em ritmo fixo, e os clips não têm root motion, então o Animator também nunca move o corpo.

:::tip
O estado de apresentação por personagem, como as últimas posições ou o clip sendo mostrado, fica no contexto, igual ao estado de simulação. Os estados de runtime são compartilhados por todos os personagens que rodam o grafo ([regra 1](./the-contract.md#1-runtime-states-and-conditions-hold-configuration-only)).
:::

## Quando o tempo para {/* #when-time-stops */}

Com `Time.timeScale` em `0`, nenhum passo fixo roda, então nenhuma máquina faz tick nem muda de estado. `OnFrame` continua rodando a cada frame, então um personagem pausado continua sendo desenhado, e uma máquina que controla um menu de pausa ainda consegue apresentá-lo, usando o tempo não escalado.
