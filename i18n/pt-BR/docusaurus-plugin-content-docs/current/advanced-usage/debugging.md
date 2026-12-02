---
sidebar_position: 9
description: Acompanhe uma máquina rodando no seu grafo, e leia os seus valores no inspector.
---

# Depuração no Modo de Jogo

## Destaque ao vivo {/* #live-highlighting */}

No modo de jogo, selecione um GameObject com um `StateMachineHost` e dê um duplo clique no grafo no seu campo **State Machine**.

| | Aparência |
|---|---|
| **O estado ativo** | Contornado em âmbar. A sua faixa cinza vira uma barra de progresso: o progresso que o estado reporta através de [`Progress`](./built-in-nodes.md#when-done), ou então a sua saída mais curta baseada só no tempo, como `Ticks In State ≥ 20`. |
| **Um estado em espera** | Um sem nenhum dos dois, que fica até algo acontecer, mostra no lugar listras âmbar rolando pela sua faixa. |
| **A transição que acabou de ser tomada** | Âmbar e em negrito, com um pulso correndo por ela, por meio segundo depois que o estado é entrado. |
| **O que acabou de ser deixado** | O estado e a transição tomada para entrar nele ficam vermelho-tomate e desaparecem ao longo de um segundo. |
| **Todas as outras transições** | Ficam em segundo plano, esmaecidas, incluindo as de Any State. |

![O grafo da Ellen no modo de jogo: Combo 2 está ativo, contornado em âmbar, com a transição de Combo 1 em âmbar. Combo 1 e a transição para ele desaparecem em vermelho-tomate.](/img/editor/ellen-graph-live.png)

Ele acompanha uma máquina por vez, a do GameObject selecionado, então mil máquinas rodando não custam nada aqui. Ele só lê o runner, e não faz nada enquanto a janela está fechada.

### Submáquinas {/* #sub-machines */}

Em uma [submáquina](./sub-machines.md), uma transição que passou por nós Entry ou Exit acende cada um deles, em qualquer canvas em que estejam desenhados.

Enquanto a janela mostra um canvas em que o estado ativo não está, como a raiz enquanto o personagem está dentro de Climb, a caixa da submáquina em que ele está recebe o contorno âmbar no lugar, com as listras rolando, já que uma submáquina não tem duração própria. Uma linha no lugar do subtítulo da caixa diz onde lá dentro o personagem está, como `▸ Hang`. Mudar de estado lá dentro mantém a caixa marcada; sair dela faz a caixa desaparecer em vermelho-tomate, como acontece com um estado.

### Acompanhando o estado ativo {/* #following-the-active-state */}

Quando um estado fica ativo fora da área visível, o canvas se desloca para centralizá-lo, no mesmo zoom, como a janela do Animator. Ele só se move quando o estado ativo muda, então você pode navegar livremente enquanto um estado está em espera, e um deslocamento que você mesmo começa tem prioridade.

O destaque ao vivo e o acompanhamento são ligados e desligados pelo menu do canvas do grafo: clique com o botão direito em um ponto vazio do canvas e escolha **Turn Off Live Highlighting** ou **Stop Following the Active State**, e as mesmas entradas os ligam de novo. As configurações são guardadas nas preferências do Editor, então elas sobrevivem a reinicializações.

## A seção Info {/* #the-info-section */}

O Blackboard na janela do grafo mostra apenas o valor padrão de cada variável; o Graph Toolkit não tem como mostrar os valores de uma máquina rodando. Esses valores ficam no host.

No modo de jogo, todo inspector de `StateMachineHost` tem uma seção **Info**, do jeito que a de um Rigidbody mostra a sua velocidade:

| Campo | |
|---|---|
| **State** | O estado ativo, com as submáquinas em que ele está, como `Climb › Hang`. |
| **Ticks In State** | Quantos passos fixos ele já rodou, do jeito que Ticks In State vê. |
| Um campo por [valor de contexto](./context-values.md) | O valor como as condições do grafo o veem neste momento, enums pelo nome. |

Ela é atualizada dez vezes por segundo e só lê. Um getter que lança uma exceção mostra o erro no tooltip do seu campo em vez de quebrar o inspector. Um host com o seu próprio editor customizado a substitui.

## Dando nome à máquina {/* #naming-the-machine */}

Os diagnósticos dão nome à máquina pelo seu asset e pelo seu dono:

```
[StateMachine] 'Character' on 'Player': ...
```

`StateMachineHost` define `Owner` como o nome do GameObject e `DebugContext` como o GameObject, então clicar na mensagem no console o seleciona. Uma máquina que você [roda você mesmo](./driver-and-clock.md#running-a-machine-yourself) pode definir os dois:

```cs
var machine = new RuntimeStateMachine<CharacterContext>(asset, context)
{
    Owner = name,
    DebugContext = gameObject,
};
```
