---
sidebar_position: 3.5
description: Mantenha os estados e as transições do seu controller do Animator, e controle-o através de parâmetros.
---

# Controlando um Animator

O grafo decide o que um personagem está fazendo; o seu **controller do Animator** decide como isso aparece, com os estados, as transições e as blend trees que ele já tem. Você não reconstrói um controller em torno do grafo, e nada toca estados do Animator pelo nome.

Os estados avisam o Animator através de **parâmetros**, e nada lê o Animator de volta, então a simulação nunca depende dele.

| Onde | O quê | Exemplo |
|---|---|---|
| `OnEnter` e `OnExit` | O que o grafo decidiu: parâmetros que espelham o estado, definidos quando ele é entrado e limpos quando ele é deixado. | Um bool `Grounded`, um int `ComboStep`. |
| `OnFrame` | Valores contínuos para blend trees, a cada frame. | Um `Speed` a partir do input de movimento, um `VerticalSpeed` a partir do corpo. |

```cs
public sealed class Airborne : RuntimeState<CharacterContext>
{
    public override void OnEnter(CharacterContext c, in StateInfo info) => c.Animator.SetBool(Grounded, false);
    public override void OnExit(CharacterContext c, in StateInfo info) => c.Animator.SetBool(Grounded, true);
}

public sealed class Locomotion : RuntimeState<CharacterContext>
{
    public override void OnFrame(CharacterContext c, in StateInfo info) =>
        c.Animator.SetFloat(Speed, c.Input.Move.magnitude * RunSpeed, 0.08f, Time.deltaTime);
}
```

`OnEnter` e `OnExit` rodam no passo fixo, e o Animator pega os valores na sua próxima atualização, que é tudo de que a apresentação precisa. Definir um parâmetro não muda nada que uma condição lê, então não quebra [o contrato](./the-contract.md): a simulação continua no `OnTick`, e o `OnFrame` continua sendo só apresentação.

## Mantendo os dois em sincronia {/* #keeping-the-two-in-step */}

### Prefira bools e ints espelhados a triggers {/* #prefer-mirrored-bools-and-ints-to-triggers */}

Vários ticks podem rodar entre duas atualizações do Animator, então um estado pode ser entrado e deixado antes de o Animator olhar. Um bool definido e limpo nesse meio-tempo simplesmente nunca é visto, o que não tem problema. Um trigger continua definido, e dispara depois que o seu estado já se foi.

Quando um trigger é a ferramenta certa, como para reiniciar uma reação a golpe a cada novo golpe, defina-o no `OnEnter` e resete-o no `OnExit`:

```cs
public override void OnEnter(CharacterContext c, in StateInfo info)
{
    c.Animator.SetBool(Hurt, true);    // espelha o estado
    c.Animator.SetTrigger(Hit);        // reinicia a reação, inclusive em reentradas
}

public override void OnExit(CharacterContext c, in StateInfo info)
{
    c.Animator.SetBool(Hurt, false);
    c.Animator.ResetTrigger(Hit);      // um que o Animator não consumiu não pode se repetir depois que ela se recuperou
}
```

### O Animator precisa permitir o que o grafo permite, quando ele permite {/* #the-animator-must-allow-what-the-graph-allows-when-it-allows-it */}

Se o grafo deixa um personagem atacar no tick em que aterrissa, a partir de um aperto guardado no buffer durante o ar, o estado de aterrissagem do controller precisa de uma transição para o ataque.

E o grafo nunca espera um blend terminar. Defina o **Interruption Source** das suas transições como **Next State**, para que as próprias transições do destino possam interromper um blend. Caso contrário, o Animator termina o blend primeiro, e até lá o grafo pode já estar dois estados à frente, em algum lugar para o qual o Animator não tem transição, e um ataque é tocado sobre uma pose parada.

### O timing de gameplay fica no grafo {/* #gameplay-timing-stays-in-the-graph */}

Janelas de combo, janelas de acerto e saídas são [Ticks In State](./built-in-nodes.md#ticks-in-state) e [When Done](./built-in-nodes.md#when-done). Um exit time do Animator só molda o visual, como uma aterrissagem se acomodando no idle. Ele nunca encerra um estado.

### Leia o que a simulação leu {/* #read-what-the-simulation-read */}

O `OnFrame` lê a mesma intenção que o `OnTick` usou, a partir do contexto, e não do dispositivo, então o visual segue o input do tick.

Valores guiados por input são intenção, não movimento: empurrar uma parede mostra o personagem correndo no lugar, o que a maioria dos jogos aceita. Use a velocidade medida do corpo onde você quer movimento, como uma velocidade vertical para queda e aterrissagem. E dê um parâmetro só aos estados que o leem: um ataque que prende o personagem no lugar ignora um `Speed` alto, desde que só a blend tree de locomoção o leia.

## No exemplo {/* #in-the-sample */}

Os estados da [Ellen](../samples/ellen-state-machine.md#her-animator) funcionam desse jeito:

| Parâmetro | Tipo | Definido por |
|---|---|---|
| `Grounded` | Bool | Airborne: false ao entrar, true ao sair. |
| `ComboStep` | Int | Cada golpe do combo: o seu passo ao entrar, 0 ao sair. Um golpe encadeado sai e entra no mesmo tick, então o Animator só vê o próximo passo. |
| `Hurt` | Bool | Hurt: true ao entrar, false ao sair. |
| `Hit` | Trigger | Hurt: definido ao entrar, resetado ao sair. |
| `Dead` | Bool | Death: true ao entrar, false ao sair. |
| `Speed` | Float | O `OnFrame` de Locomotion, a partir do input de movimento. 0 em todos os outros estados. |
| `VerticalSpeed` | Float | O `OnFrame` de todo estado, a partir da velocidade medida do corpo. |

O controller dela aterrissa sozinho, com uma aterrissagem que é tocada parada no lugar e cede quando ela se move, pula ou ataca. Ele segue `ComboStep` ao longo do combo, e toda transição pode ser interrompida pelas do seu destino.
