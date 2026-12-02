---
sidebar_position: 1
description: Aprenda com o exemplo Ellen State Machine.
---

# Ellen State Machine

Este exemplo é a Ellen do 3D Game Kit, reconstruída em torno de um grafo: locomoção, um pulo, um combo de quatro golpes com janelas de Ticks In State, golpes recebidos e morte através do Any State, e respawn. Caixas quebráveis rodam um segundo tipo de grafo ao lado dela, então uma única cena mostra duas máquinas com contextos diferentes.

Tudo o que move a Ellen acontece no `OnTick`, a partir da superfície de input dela, em passos fixos. O writer de teclado só escreve intenções, e o controller do Animator dela mantém os seus próprios estados e transições, guiado por parâmetros que os estados dela definem.

## Instalação {/* #installation */}

Importe o exemplo através do **Package Manager**.

1. Abra `Window/Package Manager`.
2. Selecione `My State Machine` na lista `In Project`.
3. No painel direito, selecione a aba **Samples**.
4. Clique no botão `Import` do item `Ellen State Machine`.

Os arquivos do exemplo serão instalados em `Samples/My State Machine/<version>/Ellen State Machine`.

O exemplo precisa do [fixed-input](https://fixed-input.mygamedevtools.com) e do **Input System**: os scripts dele só compilam quando o fixed-input está instalado. Veja [Compatibilidade](../getting-started/compatibility.md#samples).

## Compatibilidade com Scriptable Render Pipeline {/* #scriptable-render-pipeline-compatibility */}

Os materiais usam o shader Standard do pipeline built-in, então são renderizados no pipeline built-in do jeito que estão. Ao importar o exemplo em um projeto com um **Scriptable Render Pipeline** ativo, uma caixa de diálogo aparecerá perguntando se você deseja atualizar automaticamente os materiais do exemplo.
Ele pode atualizá-los para **URP** ou para **HDRP**.

## Testando o Exemplo {/* #playing-the-sample */}

Abra `Scenes/EllenStateMachine` e entre no modo de jogo.

| Tecla | Ação |
|---|---|
| <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> ou setas | Mover |
| <kbd>Space</kbd> | Pular |
| <kbd>J</kbd> ou clique esquerdo | Atacar. Aperte de novo dentro da janela para o próximo golpe. |
| <kbd>H</kbd> | Receber um golpe |

Selecione a Ellen e dê um duplo clique no grafo no componente **State Machine** para ver o grafo acompanhá-la: o estado ativo fica contornado em âmbar, com o seu progresso na sua faixa, a transição que ela acabou de tomar pulsa em âmbar, e onde ela acabou de estar desaparece em vermelho-tomate. Veja [Depuração no Modo de Jogo](../advanced-usage/debugging.md).

Acerte uma caixa três vezes para quebrá-la; ela volta cinco segundos depois.

O painel no canto mostra o estado ativo, há quanto tempo ele está rodando, a vida da Ellen e os controles. É uma tela de UI Toolkit construída com o UI kit da My Gamedev Tools, que vem dentro do exemplo, em `Scripts/Runtime/MyGamedevToolsUI`; os jogos nunca dependem dele.

## O grafo da Ellen {/* #ellens-graph */}

O grafo da Ellen mostra a maior parte do pacote em um só lugar. Aqui ele está desenhado em três partes, que se encontram em **Locomotion**; no editor, é um único grafo.

### Movimento e pulo {/* #moving-and-jumping */}

O **Entry** a inicia em **Locomotion**, com uma transição **Always**. **Airborne → Locomotion** espera pela variável `IsGrounded` do Blackboard, para que ela possa agir no instante em que aterrissa. Mostrar a aterrissagem em si fica a cargo do controller do Animator dela: veja [O Animator dela](#her-animator).

```mermaid
flowchart LR
    E([Entry]) -->|Always| L[Locomotion]
    L -->|Jump Pressed| A[Airborne]
    A -->|IsGrounded| L
```

### O combo {/* #the-combo */}

**Combo 1** a **Combo 4** são um único estado de runtime, `MeleeAttack`, usado quatro vezes com opções diferentes: um passo do combo, um avanço, uma janela de acerto e um dano. Cada encadeamento é *Attack Pressed* AND *Ticks In State ≥ abertura* AND *Ticks In State < saída*, e cada saída é *Ticks In State ≥ saída*: as janelas de tempo de estado e os tempos de saída do Animator do 3D Game Kit, em passos fixos.

```mermaid
flowchart TD
    L[Locomotion] -->|Attack Pressed| C1[Combo 1]
    C1 -->|"Attack Pressed<br/>AND janela"| C2[Combo 2]
    C2 -->|"Attack Pressed<br/>AND janela"| C3[Combo 3]
    C3 -->|"Attack Pressed<br/>AND janela"| C4[Combo 4]
    C1 & C2 & C3 & C4 -->|"Ticks In State ≥ saída"| L
```

### Golpes e morte {/* #hits-and-death */}

**Any State → Death** quando `Health ≤ 0`, e um segundo **Any State (Re-entry)** → **Hurt** com *Was Hit* AND `Health > 0`, com Can Transition To Self ligado, para que cada golpe reinicie o stagger. Death volta para **Locomotion** passando por **Respawn**, depois de um número de ticks.

**Hurt** sai depois de 22 ticks, ou assim que `HasMoveInput` for verdadeiro quando o knockback de 10 ticks acabar: duas regras em uma transição, então se mover interrompe o resto do stagger.

```mermaid
flowchart LR
    AS([Any State]) -->|"Health ≤ 0"| D[Death]
    D -->|Ticks In State| R[Respawn]
    R -->|Ticks In State| L[Locomotion]
    AR(["Any State (Re-entry)"]) -->|"Was Hit AND<br/>Health > 0"| H[Hurt]
    H -->|"Ticks In State ≥ 22<br/>ou HasMoveInput AND Ticks In State ≥ 10"| L
```

### A superfície de input {/* #the-input-surface */}

Os estados e as condições da Ellen leem o input de `EllenInput`, uma superfície do fixed-input, e de nada mais:

```cs
public sealed class EllenInput : MonoBehaviour
{
    public Vector2 Move;                                 // uma direção, não um movimento
    [FixedInputWindow(8)] public FixedInputEvent Attack;
    [FixedInputWindow(6)] public FixedInputEvent Jump;
    public FixedInputEvent Hit;                          // escrito por aquilo que a fere
}
```

*Attack Pressed*, *Jump Pressed* e *Was Hit* são nós `Condition<int>` cujo valor é a janela de buffering: cada um faz peek da sua intenção no `Evaluate` e a consome no `OnTaken`. Neste exemplo, um writer de teclado preenche a superfície, mas um agente scriptado, um replay ou uma mensagem de rede poderiam fazer isso, e o grafo a leria do mesmo jeito. Veja [Com o fixed-input](../advanced-usage/fixed-input.md).

### Valores de contexto {/* #context-values */}

As leituras simples são valores de contexto, não classes de condição:

```cs
[Serializable]
public sealed class EllenValues : ContextValues<EllenContext>
{
    protected override void Define(Builder b)
    {
        b.Bool("IsGrounded", c => c.Body.IsGrounded);
        b.Bool("HasMoveInput", c => c.Input.Move.sqrMagnitude > 0.01f);
        b.Int("Health", c => c.Body.Health);
    }
}
```

### Simulação e apresentação {/* #simulation-and-presentation */}

O `OnTick` simula e o `OnFrame` apresenta. O `OnFrame` interpola o visual entre os passos e alimenta o Animator com os seus parâmetros contínuos. O root motion dos clipes é achatado, e o avanço de cada ataque é simulado no lugar dele, então um jogador e um replay percorrem a mesma distância.

### O Animator dela {/* #her-animator */}

O controller do Animator da Ellen é um controller comum, com os seus próprios estados e transições, como o de qualquer personagem seria. Os estados dela o guiam através de parâmetros, e nada o lê de volta:

* **Ao entrar e ao sair:** Airborne define `Grounded`, cada golpe do combo define `ComboStep`, Hurt define `Hurt` e dispara um trigger `Hit` que ele reseta ao sair, e Death define `Dead`.
* **A cada frame:** `Speed` a partir do input de movimento, e `VerticalSpeed` a partir do corpo.

O controller aterrissa sozinho: Airborne → Landing com `Grounded`, depois Landing se acomoda em Locomotion, ou cede na hora quando ela se move, pula ou ataca. Ele segue `ComboStep` ao longo do combo, e o Interruption Source de toda transição é Next State, então o Animator nunca fica para trás do grafo. Veja [Controlando um Animator](../advanced-usage/driving-an-animator.md).

## As caixas quebráveis {/* #the-breakable-boxes */}

As caixas rodam um segundo tipo de grafo, `BoxGraph`, para um `BoxContext`. Todas as caixas compartilham o grafo `Box` compilado, cada uma com o seu próprio runner:

```mermaid
flowchart TD
    E([Entry]) -->|Always| I[Intact]
    I -->|"PendingDamage > 0"| S[Struck]
    S -->|"Ticks In State ≥ 6"| I
    AS([Any State]) -->|"Health ≤ 0"| B[Broken]
    B -->|"Ticks In State ≥ 250"| R[Respawning]
    R -->|"Ticks In State ≥ 25"| I
```

Cada nó de combo tem uma janela de acerto, um alcance e um dano. Durante a janela, o `MeleeAttack` da Ellen encontra as caixas à frente dela e soma ao dano pendente de cada uma, uma vez por golpe. Isso é tudo o que ela faz: o grafo da caixa lê `PendingDamage` como uma variável do Blackboard, e o **Struck** o consome.

O dano pendente espera até a caixa consumi-lo, então a ordem em que as máquinas fazem tick não importa, e um golpe que acerta enquanto a caixa ainda está tremendo conta assim que ela volta para Intact. É assim que as máquinas afetam umas às outras: através de estado que o grafo da outra lê, nunca controlando-a.

### Dois tipos de grafo em um assembly {/* #two-graph-types-in-one-assembly */}

Os tipos de grafo da Ellen e das caixas compartilham um assembly, então os dois desligam a inclusão automática e nomeiam o seu grafo em cada nó. Caso contrário, o menu Add de cada grafo ofereceria os estados do outro:

```cs
[Serializable]
[StateMachine(Extension, StateMachineOptions.DisableAutoInclusionOfStatesFromStateMachineAssembly)]
public sealed class EllenGraph : StateMachineGraph<EllenContext>
{
    public const string Extension = "ellenfsm";
    // ...
}

[Serializable, UseWithStateMachine(typeof(EllenGraph)), State("Ellen", null, "Melee Attack", StateMachineStyle.PlainState)]
public sealed class MeleeAttackNode : State, IStateBuilder<EllenContext> { /* ... */ }
```

## Licença {/* #license */}

A arte do exemplo vem do 3D Game Kit da Unity, sob a Unity Companion License, não sob a MIT; veja `Samples/EllenStateMachine/3D Game Kit License.md` no pacote.
