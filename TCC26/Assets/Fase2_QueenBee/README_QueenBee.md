# POP ADVENTURE — Fase 2 "The Hive": Queen Bee (rig + animação automática)

Mesmo modelo do Zombie Jackson (Fase 3): as **peças do desenho** viram um boneco articulado (rig "cut-out") e **todas as animações são geradas por código**, no ritmo de **108 BPM**. Sem Animator, sem clips, sem desenhar frame a frame.

> Testado: toda a matemática (poses, IK das pernas) e a ligação com os Transforms foram verificadas fora do Unity (24 casos, erro < 0,000002). **Não foi aberto num Unity real** — se algo aparecer fora do lugar, veja "Problemas comuns" no fim.

---

## 1. O que vem no pacote

```
Assets/Fase2_QueenBee/
  Art/QueenRig/qbee_*.png          19 peças recortadas do seu desenho (cabelo, cabeça, tronco, 2 braços em 2 partes,
                                   2 pernas em 3 partes, 2 antenas, 4 asas)
  Scripts/Runtime/
    QBRig.cs                       o componente (liga tudo, API pública)
    QBMotion.cs                    todas as poses/animações (números ajustáveis)
    QBPose.cs, QBSolver.cs         estrutura da pose + IK das pernas
  Scripts/Editor/
    QBRigBuilder.cs                menus "Pop Adventure > Fase 2 > ..."
    QBRigLayout.cs                 medidas das peças (gerado, não editar)
  README_QueenBee.md               este arquivo
```

## 2. Instalar (3 passos)

1. Copie a pasta **`Fase2_QueenBee`** inteira para dentro de **`Assets/`** do projeto (Unity 2021.3+; Built-in, URP ou URP 2D).
2. Espere compilar. No menu: **Pop Adventure > Fase 2 > Criar Queen Bee (Rig Procedural)**.
   Ele configura as 19 imagens (Sprite, **PPU 530**, pivô = articulação, Bilinear, sem compressão) e cria
   **`Assets/Fase2_QueenBee/Prefabs/QueenBee_Visual.prefab`**. Pode rodar de novo quando quiser (atualiza sem perder o que você ajustou no QBRig).
3. **Teste rápido:** menu **Pop Adventure > Fase 2 > Criar cena de teste (demo)** → Play.
   A Queen Bee passa por todas as animações em loop; o texto no canto da tela diz qual (Dormant → Intro → Idle → Voo → Ferrão → Enxame → Rajada → Orbs → Giro → Mudança de fase → Dano → Morte).

## 3. Colocar no boss da Fase 2

1. Na **Hierarquia**, selecione a **raiz do boss** (o objeto cujos pés ficam no chão).
2. Menu **Pop Adventure > Fase 2 > Colocar Queen Bee no objeto selecionado**.
   Cria o filho **`Visual`** (com `QBRig` + `Sorting Group`) e **desliga** o `SpriteRenderer`/`Animator` antigo da raiz.
   Se o boss tinha outros filhos com sprite antigo, desative-os na mão.
3. Chame a API (seção 5) a partir do seu script de boss.

Origem do desenho: **os pés** (já com ~0,34 unidade de "altura de voo" embutida nas poses). Tamanho: ~3,9 unidades de altura. Se achar grande/pequena, **escale o objeto `Visual`** (não mexa nas juntas).

**Virar para o outro lado:** o desenho olha para a **DIREITA**. Para olhar para a esquerda use `rig.SetFacing(-1)` (espelha o `scale.x` do Visual) ou vire você mesmo o `scale.x` do boss/Visual — o rig se adapta sozinho. Não use `SpriteRenderer.flipX` (são 19 peças). Opcional: marque **Auto Face** no QBRig e ela olha sozinha para o Player.

## 4. Hierarquia criada

```
Visual               (QBRig + Sorting Group, order 2)
└─ Rig               (corpo todo: pulo, giro, escala)
   └─ Hips           (quadril)
      ├─ Torso ── Head ── Hair, Antenna_L, Antenna_R
      │        ├─ ArmL_Upper ── ArmL_Lower      ArmR_Upper ── ArmR_Lower
      │        └─ WingUpper_L/R, WingLower_L/R
      ├─ LegL_Thigh ── LegL_Calf ── LegL_Foot
      └─ LegR_Thigh ── LegR_Calf ── LegR_Foot
```
L / R = lado **esquerdo / direito da TELA no desenho**. Cada junta é um GameObject com o pivô do sprite exatamente na articulação. Pernas usam IK de 2 ossos; o resto é rotação direta.

## 5. Animações e API

Todas voltam sozinhas para **Idle** quando acabam (menos `Die`). Tempos em **batidas** (1 batida = 0,556 s a 108 BPM).

| Animação | Método | Duração padrão | O que faz / momento-chave |
|---|---|---|---|
| Dormant | `PlayDormant()` / `ResetToDormant()` | contínua | Parada, cabeça baixa, asas fechadas (antes da luta) |
| Idle | `PlayIdle()` | contínua | Paira dançando no ritmo; **inclina sozinha para voar** conforme a velocidade real do boss |
| Intro | `PlayIntro()` | 8 | Acorda, abre as asas num estouro e faz pose de rainha |
| Ferrão | `PlaySting()` | 2 + 1 + 2 | Aviso (sobe, braços em V) → **mergulho** (corpo na horizontal) → recuperação |
| Enxame | `PlaySwarm()` | 4 | Junta as mãos e abre os braços **na batida 1** (invoque as abelhas aí) |
| Rajada | `PlayGust()` | 3 | Carrega para trás e **empurra o vento na batida 1** |
| Orbs de mel | `PlayOrbs()` | 5 | Mão da frente lança **a cada batida inteira, da 1 à 4** |
| Giro de diva | `PlayTwirl()` | 4 | Gira 2 voltas sobre si mesma e termina em pose |
| Mudança de fase | `PlayPhaseChange()` | 4 | Braços e asas para o alto, treme |
| Morte | `PlayDie()` | ~1,1 s + fica | Cambaleia, cai para trás e **fica no chão** (não volta) |
| Dano | `Hurt()` | 0,7 s | Recuo **sobreposto** a qualquer animação (mín. 0,2 s entre um e outro) |

Genérico, com duração própria: `rig.Play(QBAnim.Orbs, 6f);`
Ferrão em etapas (para o mergulho durar o tempo do SEU movimento): `rig.Play(QBAnim.Sting, 2f, 0)` (aviso) → `rig.Play(QBAnim.Sting, 0.8f, 1)` (mergulho) → `rig.Play(QBAnim.Sting, 2f, 2)` (recuperação); ou `rig.PlayStingSequence(aviso, mergulho, recuperação)` (em batidas).

Outros: `rig.SetPhase(1..3)` (intensidade da dança), `rig.SetFacing(+1/-1)`, `rig.FaceTowards(posicaoMundo)`, `rig.Current`, `rig.IsDead`, `rig.IsBusy`, evento `rig.AnimationFinished` (`Action<QBAnim>`, dispara quando uma animação/sequência termina). Todos os `PlayXxx()` sem parâmetro aparecem no seletor de **UnityEvent**.

### Exemplo no script do boss

```csharp
using UnityEngine;
using PopAdventure.QueenBee;

public class QueenBossExemplo : MonoBehaviour
{
    QBRig rig;

    void Awake() { rig = GetComponentInChildren<QBRig>(); }

    void Start()
    {
        // opcional: use o MESMO relógio de batidas da sua música (devolve a posição em BATIDAS, contínua)
        // QBRig.BeatSource = () => MeuRelogio.PosicaoEmBatidas;
        rig.PlayIntro();
        rig.AnimationFinished += anim => { if (anim == QBAnim.Intro) IniciarLuta(); };
    }

    void IniciarLuta() { rig.SetPhase(1); }

    public void AtaqueEnxame()   { rig.PlaySwarm();  Invoke(nameof(SpawnAbelhas), 60f / 108f); } // na batida 1
    public void AtaqueFerrao()   { rig.PlaySting(); }
    public void AtaqueRajada()   { rig.PlayGust(); }
    public void AtaqueOrbs()     { rig.PlayOrbs(); }
    public void AtaqueGiro()     { rig.PlayTwirl(); }
    public void MudarFase(int f) { rig.SetPhase(f); rig.PlayPhaseChange(); }
    public void LevarDano()      { rig.Hurt(); }
    public void Morrer()         { rig.PlayDie(); }

    void SpawnAbelhas() { /* instancie as abelhas aqui */ }
}
```

**Relógio de batidas.** Sem nada configurado, o rig usa um relógio interno (`bpm` = 108 e `Time`/`dspTime`). Se a sua música já tem um relógio (como o `AudioSettings.dspTime` da sua fase), ligue-o com `QBRig.BeatSource = () => seuRelogio;` (global) ou `rig.BeatSourceOverride = ...` (só esta instância) para a dança ficar **colada na música**. O valor precisa ser a posição em **batidas**, não em segundos.

## 6. Campos do QBRig (Inspector)

| Campo | Padrão | Para quê |
|---|---|---|
| Bpm / Use Dsp Time / Beat Offset Seconds | 108 / off / 0 | relógio interno (só vale se não ligar `BeatSource`) |
| Art Faces Left | off | só se trocar o desenho por um que olhe para a esquerda |
| Knee Bend Left / Right | 0 | 0 = joelho dobra como no desenho; ±1 força o lado (se algum joelho dobrar ao contrário) |
| Crossfade Seconds | 0.12 | suavização entre animações |
| Fly Speed | 4 | velocidade (u/s) em que ela se inclina o máximo no voo |
| Fly Threshold | 0.3 | velocidade mínima para começar a inclinar |
| Motion Source | vazio = pai | objeto que realmente se move (para medir a velocidade) |
| Auto Face / Face Target | off / vazio=Player | vira sozinha para o alvo |
| Demo Loop | off | toca todas as animações em loop (teste) |

Para **mudar o jeito dos movimentos**: abra `QBMotion.cs`. Cada animação é uma função com números comentados (graus/unidades); `DefaultBeats` define as durações.

## 7. Como funciona (resumo)

- Cada frame o `QBRig` calcula uma **pose** (`QBPose`: ângulos e deslocamentos relativos ao desenho) a partir do **tempo em batidas** e aplica nos Transforms. O repouso é lido da hierarquia no `Awake`.
- Pernas: **IK de 2 ossos** (pé "grudado" onde a pose manda, joelho dobra para o lado do desenho). Braços/asas/cabelo/antenas: rotações. O cabelo "pende" (compensa a inclinação do corpo).
- Transições: *crossfade* a partir da pose congelada. Dano: pose extra somada por cima.
- Giro de diva: gira o `scale.x` do `Rig` (cos) — efeito "papel girando", comum em 2D.

## 8. Limitações conhecidas

- **As asas não vieram separadas no desenho**; reconstruí as 4 asas (2 de cima + 2 de baixo) a partir da imagem composta, preenchendo as partes escondidas com o padrão de favo. As de baixo ficam pequenas. Se você tiver as asas separadas (PNG), mande: eu troco as peças e reajusto os pivôs.
- As pernas dobram "para dentro" como no desenho original; por isso os levantamentos de perna são pequenos. Em dobras grandes os joelhos podem mostrar uma emenda leve.
- Pose de morte: o cabelo se espalha para trás da cabeça e pode passar um pouco do tamanho do corpo; ela deita rente ao chão (ponto mais baixo ≈ 0,4 u abaixo da origem: mãos/cabelo). Ajuste em `QBMotion.Die` (`0.58f - CenterY`).
- O rig só anima o **corpo**. Deslocamentos (mergulho até o jogador, orbs, abelhas, dano no player) são do seu script de boss.

## 9. Problemas comuns

| Sintoma | Solução |
|---|---|
| "QBRig: junta ... não atribuída" | Rode o menu **Criar Queen Bee** de novo, ou no QBRig clique com o botão direito > **Preencher juntas pelos nomes** |
| Peças desalinhadas / espalhadas | A pasta `Art/QueenRig` precisa estar completa (19 PNGs) e passar pelo menu (ele define o PPU 530 e os pivôs) |
| Ela aparece do tamanho errado | Escale o objeto **Visual**, nunca as juntas |
| Olha para o lado errado | `rig.SetFacing(-1)` (ou `scale.x = -1` no Visual) |
| Aparece atrás do cenário | Ajuste **Sorting Group > Order in Layer** no `Visual` (padrão 2) |
| Dança fora do tempo da música | Ligue `QBRig.BeatSource` ao relógio da música (em **batidas**) |
| Um joelho dobra ao contrário | `Knee Bend Left/Right` = +1 ou -1 |

## 10. Pré-visualizações

Veja as folhas `1_Idle_Voo_Dano.png` ... `4_Giro_Fase_Morte.png` e o `QueenBee_demo.gif` enviados junto (mesma matemática do Unity, renderizada fora dele).
