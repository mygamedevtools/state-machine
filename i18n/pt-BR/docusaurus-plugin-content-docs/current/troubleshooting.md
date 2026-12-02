---
sidebar_position: 5
---

# Soluções de Problemas

## A máquina nunca começa {/* #the-machine-never-starts */}

```
'Character' has no initial state: no Entry rule passed and Entry has no Always fallback.
```

O Entry precisa de uma transição cuja única condição seja **Always**, para que sempre haja um estado em que começar. O grafo marca a falta dela como um erro; corrija o marcador no **Entry** e salve. Veja [Entry](./advanced-usage/built-in-nodes.md#entry).

Se o host loga `No state machine assigned`, o campo **State Machine** dele está vazio.

Uma [submáquina](./advanced-usage/sub-machines.md) precisa do mesmo: um Entry com uma transição Always. A falta dele é marcada na caixa da submáquina ou no seu Entry.

## Um grafo registra erros depois de salvar ou atualizar {/* #a-graph-logs-errors-after-saving-or-upgrading */}

```
Assets/Characters/Player.charfsm: 'Hang' can't have an Always transition ('Hang → Over'): only Entry can. To leave the state when it finishes, use When Done.
```

O importador registra todo erro, então um grafo que uma atualização deixou inválido diz isso assim que é reimportado. Cada erro deixou algo de fora do asset compilado, ou impede a máquina de começar; a mensagem nomeia o estado ou a transição e, dentro de uma submáquina, o caminho dela. Abra o grafo, corrija o marcador e salve.

Antes da 0.5.0, alguns desses erros só eram marcados no grafo, então um grafo que importava em silêncio antes pode registrar um agora. Um comum é uma transição Always saindo de um estado que não é Entry, um erro desde a 0.3.0: para sair de um estado assim que ele rodou uma vez, use Ticks In State ≥ 1; para sair dele quando termina, use [When Done](./advanced-usage/built-in-nodes.md#when-done).

Para encontrar todos os grafos com erros sem abrir cada um, [valide-os por código](./advanced-usage/diagnostics.md#from-code).

## Uma submáquina sai para o lugar errado, ou lança uma exceção ao sair {/* #a-sub-machine-leaves-to-the-wrong-place-or-throws-when-it-leaves */}

```
'Character': 'Climb' was left through Exit 'Drop', but no route from its box passed: give the box a transition whose only condition is Exited Via 'Drop'.
```

Toda saída precisa de uma rota cuja única condição seja Exited Via escolhendo-a, e a validação marca uma saída sem ela. Uma rota que testa mais é verificada antes da simples, então adicione condições ali em vez de na rota simples. Veja [Transições desenhadas a partir da caixa](./advanced-usage/sub-machines.md#transitions-drawn-from-the-box).

Uma transição desenhada a partir da caixa sem Exited Via dispara a partir de **todo** estado lá dentro, não quando a submáquina termina. Para sair quando ela terminar, leve os seus estados a uma Exit.

## Uma máquina não faz tick {/* #a-machine-doesnt-tick */}

Verifique as causas nesta ordem:

1. **Ela não está registrada.** Uma máquina que você [executa por conta própria](./advanced-usage/driver-and-clock.md#running-a-machine-yourself) precisa de `StateMachineDriver.Register` além de `Start`. Um `StateMachineHost` faz as duas coisas enquanto está habilitado.
2. **Outro pacote substituiu o player loop.** Se `StateMachineDriver.IsInstalled` é `false` no modo de jogo, um pacote chamou `PlayerLoop.SetPlayerLoop` com uma cópia tirada antes de o driver se instalar. Chame `StateMachineDriver.Reinstall()` depois que o outro pacote tiver se instalado.
3. **Não há passo fixo.** O driver faz tick a partir da fase de fixed update. Com `Time.timeScale` em `0`, nenhum passo fixo roda, então nenhuma máquina faz tick; o `OnFrame` continua rodando.

Se o console diz que o player loop não tem uma fase FixedUpdate ou Update, o projeto monta o seu próprio loop: faça o tick das máquinas com `RuntimeStateMachine.Tick` a partir de um loop que o projeto controle.

## Uma transição nunca dispara {/* #a-transition-never-fires */}

* **A regra está vazia.** Uma regra vazia, ou um grupo And ou Or vazio, nunca dispara. A transição tem um marcador de aviso.
* **A regra foi ignorada.** Qualquer marcador de aviso na transição significa que o importador deixou aquela regra de fora. A mensagem diz por quê, como uma variável que não é um valor de contexto.
* **Uma regra irmã anterior venceu.** Duas regras saindo do mesmo estado passaram juntas e a que foi criada primeiro disparou. O console nomeia as duas. Torne as condições mutuamente exclusivas. Veja a [regra 5](./advanced-usage/the-contract.md#5-when-sibling-rules-pass-together-creation-order-decides).
* **É uma transição de Any State para o estado ativo.** O Any State nunca entra de novo no estado que já está ativo, a menos que **Can Transition To Self** esteja ligado.
* **A máquina acabou de entrar no estado.** Um estado sempre recebe um `OnTick` antes de poder ser deixado, então uma transição saindo dele dispara, no mínimo, no passo seguinte.

## Um aperto é gasto pela transição errada {/* #a-press-is-used-up-by-the-wrong-transition */}

Uma condição está consumindo no `Evaluate`. Mova o consumo para o `OnTaken` e deixe o `Evaluate` apenas com um peek. Veja a [regra 2](./advanced-usage/the-contract.md#2-evaluate-peeks-ontaken-consumes).

## O estado de um personagem aparece em outro {/* #one-characters-state-shows-up-on-another */}

Um estado ou uma condição de runtime está guardando dados por personagem em um campo. Uma única instância é compartilhada por todos os personagens que executam o grafo; mova esses dados para o contexto. Veja a [regra 1](./advanced-usage/the-contract.md#1-runtime-states-and-conditions-hold-configuration-only).

## Um estado se comporta de forma diferente em frame rates diferentes {/* #a-state-behaves-differently-at-different-frame-rates */}

Ele está simulando no `OnFrame`, ou medindo com `Time.deltaTime`. Simule no `OnTick`, e meça durações com `info.TicksInState`. Veja a [regra 3](./advanced-usage/the-contract.md#3-simulate-in-ontick-measured-in-ticks).

## Iniciar, fazer tick ou parar uma máquina lança uma exceção {/* #starting-ticking-or-stopping-a-machine-throws */}

```
'Character' was started, ticked or stopped from inside one of its own callbacks.
Change state through conditions, and leave driving the machine to its owner.
```

Um estado ou uma condição chamou `Start`, `Tick` ou `Stop` na sua própria máquina, ou desabilitou o host que a executa, de dentro de um callback. Em vez disso, mude algo que uma condição lê, e deixe o grafo mudar de estado no próximo tick. Veja a [regra 4](./advanced-usage/the-contract.md#4-change-state-through-the-graph-never-from-inside-a-callback).

## A importação falha {/* #the-import-fails */}

O importador nomeia o estado ou a condição cujo `Build()` lançou uma exceção, retornou null ou retornou um objeto que não é `[Serializable]`. Marque todo estado e toda condição de runtime com `[Serializable]`, e construa-os apenas a partir das opções do nó. Veja a [regra 6](./advanced-usage/the-contract.md#6-every-object-build-returns-is-serializable-and-built-from-options-alone).

Um nome de opção que não corresponde, ou que guarda outro tipo, faz `this.Option<T>(name)` lançar uma exceção nomeando o estado. Compartilhe uma `const` entre `OnDefineOptions` e `Build`.

## O Blackboard não oferece nenhum tipo {/* #the-blackboard-offers-no-types */}

O grafo encontra os seus tipos a partir da sua classe `ContextValues<TContext>`. Sem nenhuma, ou com mais de uma para o mesmo contexto, ele não oferece nada. Declare exatamente uma, em um assembly de runtime, marcada com `[Serializable]`. Veja [Valores de Contexto](./advanced-usage/context-values.md).

## Uma máquina não consegue rodar com o seu contexto {/* #a-machine-cant-run-with-its-context */}

```
'Character' can't run with a EnemyContext context: state 'Dashing' is a Dashing, built for a CharacterContext context.
```

O asset foi construído para um tipo de contexto diferente do host ou do `RuntimeStateMachine` que o executa. Atribua um grafo do tipo certo.

Se a mensagem diz que um estado **está faltando**, a classe de runtime dele foi renomeada ou apagada desde que o grafo foi importado. Reimporte o grafo.

## info.Tick não bate com o tick do fixed-input {/* #infotick-doesnt-match-fixed-inputs-tick */}

A integração com o fixed-input só instala o seu relógio quando não há nenhum relógio customizado definido. Se o projeto define `StateMachineDriver.Clock` por conta própria, esse relógio prevalece. Em vez disso, aponte o fixed-input para o relógio do projeto, e deixe o do driver como está. Veja [Com o fixed-input](./advanced-usage/fixed-input.md#a-clock-of-your-own).

## Problemas conhecidos no Graph Toolkit {/* #known-issues-in-graph-toolkit */}

Estes problemas estão no Graph Toolkit do beta do Unity `6000.7`, não neste pacote:

* **Uma `NullReferenceException` ao abrir uma janela de grafo.** Ela é lançada dentro do toolkit (`PublicDatabaseProviderImp.get_AvailableVariableTypes`), na primeira janela aberta depois que o Editor inicia e enquanto um asset está sendo importado. A janela funciona mesmo assim, e reabri-la não gera erro.
* **Um título de estado definido por código não é salvo.** Títulos renomeados no grafo são. Use o [`Rename`](./advanced-usage/authoring-from-code.md#titles) do pacote no lugar.
* **Salvar um grafo que tem uma submáquina loga um aviso:** "The type … SubgraphStateModelImp is being serialized by [SerializeReference], but is missing the [Serializable] attribute". O grafo salva e carrega corretamente.
* **Não há uma API pública para criar uma submáquina por código,** nem para definir a comparação de uma condição. Os [métodos de autoria](./advanced-usage/authoring-from-code.md) do pacote fazem as duas coisas através de internals do toolkit.
* **O toolkit ignora uma cor definida na caixa de uma submáquina;** o pacote colore a caixa na janela no lugar.
* **Os arquivos de grafo mudam a cada script reload.** Salvar um grafo grava o tipo de cada variável do Blackboard com o nome de assembly do CoreCLR, como `System.Int32, System.Private.CoreLib`. A cada script reload, o `GraphObjectStartupMigrator` do toolkit reescreve os arquivos de grafo no disco com o nome do Mono, `System.Int32, mscorlib`. As duas formas carregam o mesmo tipo. Faça commit dos grafos na forma `mscorlib` que um reload produz, para que só edições reais apareçam como mudanças.
* **Um grafo é marcado como não salvo sem nada ter sido editado.** Um grafo deixado aberto na janela durante o modo de jogo e os script reloads pode acabar marcado como não salvo, o que pede para salvar ao entrar no modo de jogo. Responder ao pedido de qualquer uma das formas é seguro. Este problema e a reescrita dos nomes de tipo foram reportados à Unity.
