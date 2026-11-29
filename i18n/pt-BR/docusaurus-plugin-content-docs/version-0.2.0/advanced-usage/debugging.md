---
sidebar_position: 9
description: Acompanhe uma máquina rodando no seu grafo, e leia os seus valores no inspector.
---

# Depuração no Modo de Jogo

## Destaque ao vivo {/* #live-highlighting */}

No modo de jogo, selecione um GameObject com um `StateMachineHost` e dê um duplo clique no grafo no seu campo **State Machine**.

* A cor de destaque do estado ativo fica animada.
* A última transição que ele tomou é desenhada em verde.

![O grafo da Ellen no modo de jogo: Combo 2 está ativo, e a transição de Combo 1 para Combo 2 está desenhada em verde.](/img/editor/ellen-graph-live.png)

Ele acompanha uma máquina por vez, a do GameObject selecionado, então mil máquinas rodando não custam nada aqui. Ele só lê o runner, e não faz nada enquanto a janela está fechada.

Desligue e ligue pelo menu do canvas do grafo: clique com o botão direito em um ponto vazio do canvas e escolha **Turn Off Live Highlighting** ou **Turn On Live Highlighting**. A configuração é guardada nas preferências do Editor, então ela sobrevive a reinicializações.

## A seção Info {/* #the-info-section */}

O Blackboard na janela do grafo mostra apenas o valor padrão de cada variável; o Graph Toolkit não tem como mostrar os valores de uma máquina rodando. Esses valores ficam no host.

No modo de jogo, todo inspector de `StateMachineHost` tem uma seção **Info**, do jeito que a de um Rigidbody mostra a sua velocidade:

| Campo | |
|---|---|
| **State** | O estado ativo. |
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
