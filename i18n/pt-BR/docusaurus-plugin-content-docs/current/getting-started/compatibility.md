---
sidebar_position: 2
description: Versões do Unity e pacotes compatíveis com o My State Machine.
---

# Compatibilidade

## Versão do Unity {/* #unity-version */}

A versão mínima suportada do Unity é a `6000.7`, a primeira versão com a API de máquinas de estados do Graph Toolkit.

:::info[Graph Toolkit]
O editor de máquinas de estados do Graph Toolkit é novo na `6000.7`, e algumas das suas imperfeições ficam visíveis. Elas estão no toolkit, não neste pacote. Veja [Problemas conhecidos](../troubleshooting.md#known-issues-in-graph-toolkit).
:::

:::info[Assinatura de Pacote]
Os tarballs das versões são assinados com a [assinatura de pacotes do UPM](https://docs.unity3d.com/6000.3/Documentation/Manual/upm-signature.html), que o **Package Manager** verifica.
O Unity 6.7 também bloqueia por padrão os pacotes de outras organizações, então o tarball exige mudar uma configuração do projeto antes.
Confira o [guia de instalação](./installation.mdx) para ver quais métodos de instalação são assinados e como permiti-los.
:::

## Versionamento {/* #versioning */}

As versões seguem o [versionamento semântico](https://semver.org/). Antes da `1.0.0`, uma versão minor ainda pode mudar a API pública; o [changelog](https://github.com/mygamedevtools/state-machine/blob/main/CHANGELOG.md) diz o que cada versão mudou.

## Pacotes {/* #packages */}

Este pacote **não tem dependências**. O Graph Toolkit vem com o Editor, e o runtime do pacote nunca toca no Graph Toolkit: o asset compilado e o runner funcionam em um build de player sem ele.

Ele é compatível com:

* `com.mygamedevtools.fixed-input` — quando ele está instalado, um assembly extra é compilado automaticamente e aponta o relógio do driver para `MyFixedTick`, para que as condições façam peek das intenções no mesmo passo com que elas foram marcadas. Sem ele, nada extra é compilado. Veja [Com o fixed-input](../advanced-usage/fixed-input.md).

## Assemblies {/* #assemblies */}

Uma máquina se estende por dois assemblies, porque o Graph Toolkit existe apenas no editor:

| Assembly | Contém | Referencia |
|---|---|---|
| Runtime | O contexto, os estados e as condições de runtime, os valores de contexto, o componente host | `MyGameDevTools.StateMachine` |
| Editor (apenas na plataforma Editor) | Os estados e as condições de autoria, o tipo de grafo, o importador | `MyGameDevTools.StateMachine`, `MyGameDevTools.StateMachine.Editor` e o seu assembly de runtime |

O Graph Toolkit faz parte do próprio Editor, então o assembly de editor não precisa de referência a ele.

## Exemplos {/* #samples */}

O exemplo [Ellen State Machine](../samples/ellen-state-machine.md) tem requisitos próprios, que o pacote não tem:

| Requer | Por quê |
|---|---|
| `com.mygamedevtools.fixed-input` | A superfície de input da Ellen é feita de intenções do fixed-input. Os scripts do exemplo só compilam quando ele está instalado. |
| `com.unity.inputsystem` | O writer de teclado lê o Input System. |

Os materiais do exemplo usam o shader Standard do pipeline built-in. Importe-o em um projeto **URP** ou **HDRP** e ele oferece a atualização dos materiais.
