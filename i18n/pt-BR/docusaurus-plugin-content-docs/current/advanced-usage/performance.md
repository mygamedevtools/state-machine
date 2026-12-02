---
sidebar_position: 10
description: Quanto uma máquina custa, e onde ficam as partes pesadas.
---

# Desempenho

Mil máquinas, cada uma verificando cerca de seis condições por tick, custam **0,13 ms por tick** no editor, menos de 1% de um passo de 20 ms, e **não alocam nada**.

Essa medição inclui as verificações de sobreposição, que não são compiladas em builds de release. Ela foi feita com o teste de desempenho do pacote no editor do Unity `6000.7.0b9` em um Apple M5 Pro; builds de player não foram medidos.

Submáquinas custam pouco: a mesma máquina com todo estado duas submáquinas para dentro, cada uma com hooks, mediu até cerca de um quarto mais lenta que a plana na mesma sessão, e continua sem alocar nada. Cada nível de aninhamento adiciona um conjunto de regras a verificar; uma máquina sem submáquinas roda os mesmos loops de antes.

## Onde fica o custo {/* #where-the-cost-lives */}

Tudo o que é pesado fica no **asset compartilhado**: as regras compiladas, a árvore de condições, os estados e condições de runtime, e os getters dos valores de contexto. Cada máquina custa um pequeno runner, que guarda apenas o asset, o seu contexto, o estado ativo e os ticks em que ele e as suas submáquinas foram entrados.

| | Por grafo | Por máquina |
|---|---|---|
| Estados, condições, regras | ✓ | |
| Getters dos valores de contexto | ✓ | |
| Estado ativo, tick de entrada | | ✓ |
| Uma chamada de `FixedUpdate` | | nenhuma: um loop para todas as máquinas |

Ler um valor de contexto chama um getter compartilhado por todas as máquinas, mais ou menos com o custo de uma classe de condição, sem nada copiado para um armazenamento por máquina. `StateInfo` é passado com `in`, então passá-lo não copia nada.

## Mantendo sem alocações {/* #keeping-it-allocation-free */}

O pacote não aloca nada por tick. Mantenha os seus próprios estados e condições do mesmo jeito:

* Busque os componentes quando o contexto é construído, nunca por tick.
* Mantenha buffers temporários no contexto, do jeito que o exemplo mantém `Collider[] HitBuffer` para a consulta de sobreposição de um golpe.
* Não capture closures por tick no `OnTick`.

## Além de dez mil máquinas {/* #past-ten-thousand-machines */}

A resposta aí é ECS com Burst e estados unmanaged: um runtime diferente, fora do escopo aqui.
