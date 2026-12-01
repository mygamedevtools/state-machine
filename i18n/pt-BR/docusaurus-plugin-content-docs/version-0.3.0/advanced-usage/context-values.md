---
sidebar_position: 5
description: Ligue variáveis do Blackboard a getters no contexto, em vez de uma classe de condição para cada uma.
---

# Valores de Contexto

A maioria das condições são leituras simples: está atacando, está dando dash, vida em zero. Em vez de uma classe de condição para cada uma, declare o que o contexto consegue fornecer, uma vez, em um assembly de runtime:

```cs
using System;
using MyGameDevTools.StateMachine;

[Serializable]
public sealed class CharacterValues : ContextValues<CharacterContext>
{
    protected override void Define(Builder b)
    {
        b.Bool ("IsAttacking", c => c.Combat.State.IsAttacking);
        b.Int  ("Health",      c => c.Combat.State.Health);
        b.Float("DashSpeed",   c => c.Dash.Speed);
        b.Enum ("Stance",      c => c.Combat.State.Stance);
    }
}
```

O Blackboard do grafo então oferece exatamente esses tipos. Crie uma variável com o nome de um valor, e use-a na condição de variável nativa do Graph Toolkit, com o dropdown de comparação incluso. O **Add Context Values** do menu do canvas cria todas as que faltam de uma vez.

## Ligação {/* #binding */}

Uma variável se liga ao valor com o **mesmo nome e tipo**, e a validação marca toda comparação cuja variável não corresponde a nenhum, com os nomes que ela poderia ter:

```
Skipped a rule on 'Idle → Dead': the variable 'HP' isn't a value of CharacterValues. Rename it to one of: IsAttacking, Health, DashSpeed, Stance.
```

Isso são ligações, não cópias. Cada comparação chama um getter compartilhado por todas as máquinas, mais ou menos com o custo de uma classe de condição, e nada é copiado para um armazenamento por máquina. Um getter lê o contexto que recebe e mais nada.

| Método do builder | Tipo no Blackboard | Comparações |
|---|---|---|
| `Bool(name, getter)` | `bool` | `=`, `≠` |
| `Int(name, getter)` | `int` | todas as seis |
| `Float(name, getter)` | `float` | todas as seis |
| `Enum<T>(name, getter)` | `T` | pelo inteiro subjacente, do jeito que o Graph Toolkit o guarda |

Os nomes precisam ser únicos, porque as variáveis se ligam pelo nome. Declare **uma** classe `ContextValues<TContext>` por tipo de contexto: sem nenhuma, o Blackboard não oferece tipos; com várias, a validação pede que você mantenha uma.

:::tip
Valores int também alimentam [Ticks In State vs Variable](./built-in-nodes.md#ticks-in-state-vs-variable), então uma duração também pode vir do contexto.
:::

## O que não é um valor {/* #what-isnt-a-value */}

Apertos de input não são valores. Eles precisam ser consumidos, então continuam sendo condições com `OnTaken`. Veja a [regra 2](./the-contract.md#2-evaluate-peeks-ontaken-consumes).

## Vendo os valores no modo de jogo {/* #seeing-them-in-play-mode */}

O Blackboard na janela do grafo mostra apenas o valor padrão de cada variável; o Graph Toolkit não tem como mostrar os valores de uma máquina rodando. O inspector do host mostra no lugar dele: veja [Depuração no Modo de Jogo](./debugging.md#the-info-section).

## Um grafo, muitos personagens {/* #one-graph-many-characters */}

Personagens que se comportam de forma parecida deveriam compartilhar um grafo, mesmo quando os seus detalhes diferem. Coloque o que difere no contexto, não no grafo:

* **Um estado que varia por personagem** delega para um componente no contexto. Um estado **Skill** pode iniciar, rodar e encerrar qualquer habilidade que o personagem tenha, uma pisada, um dash ou um projétil, então três inimigos compartilham um grafo em vez de manter três que diferem em um único estado.
* **Uma duração que varia por personagem** vem do contexto através de **Ticks In State vs Variable**, em vez de um número fixo no grafo.

O grafo continua sendo o comportamento compartilhado; o contexto é o personagem. Essa é a [regra 1](./the-contract.md#1-runtime-states-and-conditions-hold-configuration-only) do contrato, aplicada a um elenco inteiro.
