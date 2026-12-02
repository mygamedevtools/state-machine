---
sidebar_position: 4.5
description: Agrupe estados sob uma caixa, com Entry, Any State e saídas próprias, e código que roda quando ela é entrada e deixada.
---

# Submáquinas

Uma **submáquina** é uma caixa no canvas com uma máquina de estados dentro dela: o subgraph state do Graph Toolkit. Use uma quando vários estados compartilham transições ou preparação, como uma escalada com a pegada, o pendurar e a subida:

* uma transição que vale para a escalada inteira é desenhada uma vez, na caixa, em vez de a partir de cada estado dentro dela;
* a preparação e o encerramento da escalada ficam em um só lugar, seja como for que a escalada é entrada ou deixada.

No canvas raiz, Climb é uma caixa só:

```mermaid
flowchart LR
    W[Walk] -->|"Climb Pressed"| C[["Climb"]]
    C -->|"Exited Via Drop"| F[Fall]
    C -->|"Exited Via Top"| W
```

Dentro dela, o seu próprio Entry escolhe onde a escalada começa, e duas saídas levam para fora:

```mermaid
flowchart LR
    E([Entry]) -->|"Entered From Ledge"| D[Descend]
    E -->|"Always"| G[Grab]
    G -->|"When Done"| H[Hang]
    D -->|"When Done"| H
    H -->|"Down Pressed"| X1(["Exit: Drop"])
    H -->|"Up Pressed"| O[Climb Over]
    O -->|"When Done"| X2(["Exit: Top"])
```

## Criando uma {/* #creating-one */}

Ative as submáquinas na declaração do grafo:

```cs
[Serializable, StateMachine("charfsm", StateMachineOptions.SupportsSubgraphs)]
class CharacterFsm : StateMachineGraph<CharacterContext> { }
```

Depois clique com o botão direito no canvas e escolha **Create Local Subgraph**, ou selecione estados e aperte `Ctrl/Cmd+Shift+L` para movê-los para dentro de uma. Dê um duplo clique na caixa para abri-la; o breadcrumb no topo da janela leva de volta. Renomeie a caixa no Graph Inspector.

:::warning[Convertendo uma seleção]
Criar uma submáquina a partir de uma seleção mantém as transições que cruzavam a sua borda, mas as prende à caixa, e isso muda o que elas significam. Confira cada uma:

* uma transição que levava **para** um dos estados movidos agora entra pelo Entry da submáquina;
* uma transição que saía **de** um deles agora dispara a partir de todo estado dentro dela (veja [abaixo](#transitions-drawn-from-the-box));
* a ordem das transições, que é a sua prioridade, muda: as transições de um estado movido são ordenadas pelo destino, as transições para a caixa vão para o fim da lista de quem chama, em uma ordem própria, e uma segunda transição entre os mesmos dois estados movidos é descartada.

Por código, `MoveIntoSubMachine` faz a conversão e mantém o que cada transição significava: veja [Autoria por Código](./authoring-from-code.md#moving-states-into-a-sub-machine).
:::

## Dentro de uma submáquina {/* #inside-a-sub-machine */}

| Nó | |
|---|---|
| **Entry** | Obrigatório, com um fallback Always, como o da raiz. As suas regras escolhem onde quem chama cai: veja [abaixo](#where-a-caller-lands). |
| **Any State** | Opcional. Vale só para os estados dentro desta submáquina. |
| **Exit** | Sai da submáquina. Uma submáquina pode ter várias; renomeie-as no grafo para diferenciá-las, como **Top** e **Drop**. |

As saídas são vermelhas, com uma seta saindo de um colchete. No canvas do pai, a própria caixa é verde-azulada.

## Onde quem chama cai {/* #where-a-caller-lands */}

Uma transição para a caixa entra pelo Entry da submáquina, e as regras do Entry escolhem o estado. Elas são verificadas no mesmo tick, como parte da mesma transição:

* **Entered From** encaminha pelo estado que a transição deixou, sem código de jogo: `Entry → Descend: Entered From Ledge` começa a escalada em Descend quando ela é entrada a partir de Ledge, e `Entry → Grab: Always` em Grab vindo de qualquer outro lugar. O menu **Add Condition** lista os estados fora da submáquina em **Entered From**. Ela nomeia o estado deixado mesmo através de Entries aninhados.
* **Entered Via** encaminha pela transição para a caixa, para quem chama com vários caminhos de entrada: quando Grab tem duas transições para Ledge, `Entry → Hang: Entered Via Grab → Ledge #2` manda a segunda para Hang, e a primeira cai onde o Always levar. Ela também pode nomear uma entrada vinda de Any State, do Entry do canvas ou de outra caixa. O menu **Add Condition** lista as transições para a caixa em **Entered Via**.
* **Um valor de contexto** encaminha por qualquer coisa que o jogo saiba, como `At Top Edge`.
* **As suas próprias condições** podem ler `info.Previous`: no Entry de uma submáquina, ele é o estado que a transição está deixando.

## Transições desenhadas a partir da caixa {/* #transitions-drawn-from-the-box */}

No canvas do pai, as transições de uma caixa são de dois tipos.

**Uma regra condicional dispara a partir de qualquer estado dentro da submáquina.** É um Any State restrito à caixa, desenhado onde o seu destino está visível: `Ground → Drown: Deep Water` vale esteja o personagem andando, se aproximando de uma borda ou esperando em uma beirada.

**Uma regra com Exited Via encaminha uma saída.** Ela é tomada quando a submáquina chega naquela Exit, e nunca é verificada fora disso.

* Toda saída precisa de uma rota cuja **única** condição seja Exited Via escolhendo-a: para onde aquela saída leva, como `Climb → Fall: Exited Via Drop`. A validação marca uma saída sem ela.
* Uma rota que testa mais, como `Exited Via Drop` AND `Over Water`, é verificada **antes** das simples, em qualquer ordem que tenham sido desenhadas. Então a rota simples é o padrão daquela saída.
* Adicione Exited Via pelo menu **Add Condition**, que lista as saídas da caixa em **Exited Via**, e mude a saída pelo dropdown na linha dela. Ela segue a própria Exit, não o título, então renomear uma Exit mantém as suas rotas ligadas.

Duas condições não podem ser usadas em uma caixa:

* **Always**, que só Entry pode ter. Uma caixa encaminha as suas saídas com Exited Via no lugar.
* **When Done**. As regras de uma caixa disparam a partir de qualquer estado que esteja ativo dentro dela, então When Done dispararia assim que esse terminasse: Grab, antes de a escalada sequer chegar em Hang. Uma submáquina termina quando os seus estados levam a uma Exit.

## Uma transição, por todos os nós {/* #one-transition-through-every-node */}

Uma transição para uma caixa continua pelo seu Entry, e uma transição para uma Exit continua pelas rotas da caixa, no **mesmo tick**. A cadeia inteira é uma transição só, terminando em um estado:

```mermaid
flowchart LR
    H[Hang] -->|"Down Pressed"| X(["Exit: Drop"])
    X -.->|"mesmo tick"| R{"Rotas de Climb"}
    R -->|"Exited Via Drop"| F[Fall]
```

Toda condição ao longo da cadeia é encontrada verdadeira primeiro, e só então recebe `OnTaken`. Então uma regra de Entry pode testar o mesmo aperto que a transição que levou para a caixa, sem que o aperto seja consumido no meio do caminho.

Submáquinas se aninham, e uma transição de caixa pode levar a uma Exit do seu próprio canvas. Com uma submáquina Ledge dentro de Climb, `Ledge → Drop` desenhada dentro de Climb, para a própria Exit de Climb, deixa Ledge e Climb de uma vez, e só a partir dos estados da borda.

## Qual transição dispara {/* #which-transition-fires */}

Da mais geral para a mais específica (veja [Um Tick](./one-tick.md)):

1. o Any State do canvas raiz;
2. para cada submáquina em volta do estado ativo, da mais externa para a mais interna: as regras condicionais desenhadas a partir da sua caixa, depois o seu próprio Any State;
3. as transições do próprio estado ativo.

As rotas de saída de uma caixa não estão nesta lista: elas só são verificadas quando uma das suas saídas é alcançada.

## Código para a submáquina inteira {/* #code-for-the-whole-sub-machine */}

Código que pertence à submáquina inteira vai em um **Entry customizado**. Derive de `Entry`, dê a ele um atributo `[State]` próprio para que o menu Add o liste pelo nome, e implemente `IStateBuilder`:

```cs
[Serializable, State("Climb", StateMachineStyle.EntryIcon, "Climb Entry")]
public sealed class ClimbEntry : Entry, IStateBuilder<CharacterContext>
{
    public RuntimeState<CharacterContext> Build() => new ClimbHooks();
}

[Serializable]
public sealed class ClimbHooks : RuntimeState<CharacterContext>
{
    public override void OnEnter(CharacterContext c, in StateInfo info) => c.Motor.Declare(Mode.Climb);
    public override void OnExit(CharacterContext c, in StateInfo info) => c.Climb.End(); // seja como for que a escalada é deixada
}
```

Coloque-o dentro da submáquina no lugar do Entry simples. O estado de runtime que ele constrói são os **hooks** da submáquina:

| Callback | Roda |
|---|---|
| `OnEnter` | Quando uma transição entra na submáquina. |
| `OnTick`, `OnFrame` | Enquanto qualquer estado dentro dela está ativo, antes dos do próprio estado. |
| `OnExit` | Quando uma transição sai dela. |

Ao sair, o `OnExit` do estado roda primeiro, depois os hooks de cada submáquina sendo deixada, da mais interna para a mais externa. Ao entrar, os hooks de cada submáquina sendo entrada rodam da mais externa para a mais interna, depois o `OnEnter` do estado. Mudar de estado dentro de uma submáquina não roda nenhum hook.

Nos hooks, `info.Previous` e `info.Next` são os estados nas duas pontas da transição, e `info.TicksInState` conta o tempo na submáquina. Um Entry customizado no canvas raiz dá hooks para a máquina inteira, do `Start` ao `Stop`.

## Tempo em uma submáquina {/* #time-in-a-sub-machine */}

**Ticks In Sub-Machine** conta há quanto tempo uma submáquina está ativa, sem zerar quando os seus estados mudam, como o tempo na escalada para um gasto de estamina:

* em uma transição da caixa, ou no seu Any State, ela lê o tempo daquela submáquina;
* na transição de um estado, o tempo da submáquina em que o estado está, ou, no canvas raiz, o tempo desde que a máquina começou.

Ela não pode ser usada em Entry, antes de a submáquina ter começado.

## Lendo onde a máquina está {/* #reading-where-the-machine-is */}

O estado ativo é sempre um estado, nunca uma caixa: a máquina está em uma submáquina por estar em um dos estados dela.

```cs
int climb = asset.IndexOfSubMachine("Climb");          // uma vez
bool climbing = machine.IsInSubMachine(climb);         // diretamente, ou em uma submáquina aninhada dentro dela
string path = asset.GetStatePath(machine.ActiveState); // "Climb › Ledge › Hang"
```

A seção **Info** do host mostra o estado ativo com o seu caminho, e o [destaque ao vivo](./debugging.md#sub-machines) marca a caixa em que o personagem está.

## Variáveis do Blackboard {/* #blackboard-variables */}

Cada canvas tem o seu próprio Blackboard: as variáveis da raiz não aparecem dentro de uma submáquina, e o contrário também. Como uma variável se liga a um [valor de contexto](./context-values.md) pelo nome, uma variável `Health` no canvas raiz e uma dentro de Climb leem o mesmo valor. Crie as variáveis de que as condições de uma submáquina precisam no canvas dela, por exemplo com **Add Context Values** no menu do canvas dela.

## Limites {/* #limits */}

* Só são suportadas submáquinas guardadas no próprio arquivo do grafo, os subgraphs **locais** do Graph Toolkit. A validação pede para desempacotar um subgraph de outro arquivo em um local.
* Por código, submáquinas são criadas com a [API de autoria](./authoring-from-code.md) do pacote, já que o Graph Toolkit não tem uma pública. Mover uma caixa para dentro de outra submáquina por código ainda não é suportado.
