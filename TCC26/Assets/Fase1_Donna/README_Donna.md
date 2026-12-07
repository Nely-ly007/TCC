# POP ADVENTURE — Fase 1 "Disco Fever": Donna (rig + animação automática)

Mesmo modelo do Zombie Jackson (Fase 3) e da Queen Bee (Fase 2): as **peças do desenho** viram um boneco articulado (rig "cut-out") e **todas as animações são geradas por código**, no ritmo de **120 BPM**. Sem Animator, sem clips, sem desenhar frame a frame.

> Testado: a matemática (poses, IK das pernas) e a ligação do `DNRig` com os Transforms foram verificadas **fora do Unity** (30 casos, erro < 0,000003; o código real do `DNRig` rodou contra um simulador de Transform e bateu com um renderizador independente; compilação conferida contra stubs da API da Unity). **Não foi aberto num Unity real** — se algo aparecer fora do lugar, veja "Problemas comuns" no fim e me mande o erro/print.

---

## 1. O que vem no pacote

```
Assets/Fase1_Donna/
  Art/DonnaRig/dn_*.png           11 peças recortadas do seu desenho (afro, cabeça, tronco, 2 braços em 2 partes,
                                  2 coxas, 2 pernas de boca de sino) — gravadas ESPELHADAS (no arquivo olham para a DIREITA; no prefab o Visual tem Scale X = -1, então na tela ela olha para a ESQUERDA)
  Scripts/Runtime/
    DNRig.cs                      o componente (liga tudo, API pública)
    DNMotion.cs                   todas as poses/animações (números ajustáveis)
    DNPose.cs, DNSolver.cs        estrutura da pose + IK das pernas
  Scripts/Editor/
    DNRigBuilder.cs               menus "Pop Adventure > Fase 1 > ..."
    DNRigLayout.cs                medidas das peças (gerado, não editar)
  README_Donna.md                 este arquivo
```

## 2. Instalar (3 passos)

1. Copie a pasta **`Fase1_Donna`** inteira para dentro de **`Assets/`** do projeto (Unity 2021.3+; Built-in, URP ou URP 2D).
2. Espere compilar. No menu: **Pop Adventure > Fase 1 > Criar Donna (Rig Procedural)**.
   Ele configura as 11 imagens (Sprite, **PPU 300**, pivô = articulação, Bilinear, sem compressão) e cria
   **`Assets/Fase1_Donna/Prefabs/DonnaRig_Visual.prefab`**. Pode rodar de novo quando quiser (atualiza sem perder o que você ajustou no DNRig).
3. **Teste rápido:** menu **Pop Adventure > Fase 1 > Criar cena de teste (demo)** → Play.
   A Donna passa por todas as animações em loop; o texto no canto da tela diz qual (Dormant → Intro → Idle → Patinando → Pose de disco → Hustle → Giro → Patins (3 etapas) → Deslize → Mudança de fase → Dano → Morte).

## 3. Colocar no boss da Fase 1

1. Na **Hierarquia**, selecione a **raiz do boss** (o objeto cujos pés ficam no chão).
2. Menu **Pop Adventure > Fase 1 > Colocar Donna no objeto selecionado**.
   Cria o filho **`Visual`** (com `DNRig` + `Sorting Group`) e **desliga** o `SpriteRenderer`/`Animator` antigo da raiz (a animação que você tinha feito).
   Se o boss tinha outros filhos com sprite antigo, desative-os na mão.
3. Chame a API (seção 5) a partir do seu script de boss.

Origem do desenho: **os pés** (a barra das calças encosta no chão). Tamanho: ~3,9 unidades de altura. Se achar grande/pequena, **escale o objeto `Visual`** (não mexa nas juntas).

**Direção (importante):** como todos os bosses, a Donna olha para a **ESQUERDA** — ela fica no fim da fase e o player chega pela esquerda. O desenho original já olhava para a esquerda; eu **espelhei as peças no arquivo** (por isso, abrindo os PNGs em `Art/DonnaRig`, ela aparece olhando para a direita — é normal) e o prefab traz o objeto **`Visual` com `Scale X = -1`**, que desfaz o espelho: **na tela ela nasce olhando para a esquerda**, igual ao desenho. **Não mexa nesse Scale X = -1.** O rig se adapta sozinho: os patins (`SkateSpawn`), a inclinação ao patinar e as poses acompanham o lado. Se um dia precisar virá-la para a direita use `rig.SetFacing(1)` (e `rig.SetFacing(-1)` para voltar). Não use `SpriteRenderer.flipX` (são 11 peças). Opcional: **Auto Face** no DNRig faz ela olhar sozinha para o Player.

## 4. Hierarquia criada

```
Visual               (DNRig + Sorting Group, order 2)
└─ Rig               (corpo todo: pulo, giro, escala)
   ├─ SkateSpawn     (ponto no chão, na frente dela, de onde saem os patins)
   └─ Hips           (quadril)
      ├─ Torso ── Head ── Hair (o afro)
      │        ├─ ArmL_Upper ── ArmL_Lower      (braço de TRÁS, pendurado; desenhado POR CIMA do tronco)
      │        └─ ArmR_Upper ── ArmR_Lower      (braço da FRENTE, o que acena; desenhado ATRÁS do tronco)
      ├─ LegL_Thigh ── LegL_Calf ── LegL_Foot   (perna de trás, em ângulo)
      └─ LegR_Thigh ── LegR_Calf ── LegR_Foot   (perna da frente, reta)
```
L / R = lado de **TRÁS / da FRENTE** dela (L = trás, R = frente; não é esquerda/direita da tela). Cada junta é um GameObject com o pivô do sprite exatamente na articulação. Pernas usam IK de 2 ossos; o resto é rotação direta. `LegX_Foot` é uma junta **sem sprite** (o sapato faz parte da boca de sino) — serve de alvo do IK e de ponto para prender efeitos.

## 5. Animações e API

Todas voltam sozinhas para **Idle** quando acabam (menos `Die`). Tempos em **batidas** (1 batida = 0,5 s a 120 BPM).

| Animação | Método | Duração padrão | O que faz / momento-chave |
|---|---|---|---|
| Dormant | `PlayDormant()` / `ResetToDormant()` | contínua | Parada, cabeça baixa, braços moles (antes da luta) |
| Idle | `PlayIdle()` | contínua | Dança no ritmo (quadril balança, afro pulsa a cada batida, mão da frente "tchau"); **patina sozinha** conforme a velocidade real do boss |
| Intro | `PlayIntro()` | 8 | Acorda, agacha e **estoura na batida 4** na pose "Saturday Night" (dedo para o alto), depois cai no Idle |
| Pose de disco | `PlayPoint()` | 4 | Aponta para o alto (batida ~0,5) e troca para apontar para baixo (batida ~2) |
| Hustle | `PlayHustle()` | 4 | Balanço de quadril, braços alternados, pés batendo no tempo |
| Giro de diva | `PlaySpin()` | 4 | Pula girando 2 voltas sobre si mesma e termina com os braços em V |
| Lançamento de patins | `PlaySkateThrow()` | 2 + 1,5 + 2 | Preparação (inclina para trás, braço vai para trás) → **lançamento** (balanço do braço da frente, avanço do corpo) → recuperação. **Os patins saem no evento `SkateReleased`** |
| Deslize | `PlayGlide()` | 3 | Inclinada para a frente, perna de trás estendida, braços abertos |
| Mudança de fase | `PlayPhaseChange()` | 4 | Agacha, pula de braços em V e treme no ritmo |
| Morte | `PlayDie()` | ~1,3 s + fica | Cambaleia, cai para trás e **fica no chão** (não volta) |
| Dano | `Hurt()` | 0,7 s | Recuo **sobreposto** a qualquer animação (mín. 0,2 s entre um e outro) |

Genérico, com duração própria: `rig.Play(DNAnim.Spin, 6f);`

**Patins em etapas** (para o lançamento durar o tempo do SEU ataque): `rig.Play(DNAnim.SkateThrow, 2f, 0)` (preparação) → `rig.Play(DNAnim.SkateThrow, 1.5f, 1)` (lançamento) → `rig.Play(DNAnim.SkateThrow, 2f, 2)` (recuperação); ou `rig.PlaySkateSequence(preparação, lançamento, recuperação)` (em batidas).
**Quando soltar o patins:** assine `rig.SkateReleased += () => Instantiate(patinsPrefab, rig.SkateSpawn.position, Quaternion.identity);`. O evento dispara **uma vez**, `DNMotion.SkateReleaseBeat` (0,25) batida depois do início da etapa de lançamento (o braço passa pelo ponto mais baixo). `rig.SkateSpawn` já acompanha o lado para onde ela olha. O projétil, o movimento dele pelo chão e o dano são do **seu** script.

Outros: `rig.SetPhase(1..3)` (intensidade da dança), `rig.SetFacing(+1/-1)`, `rig.FaceTowards(posicaoMundo)`, `rig.Current`, `rig.IsDead`, `rig.IsBusy`, evento `rig.AnimationFinished` (`Action<DNAnim>`, dispara quando uma animação/sequência termina). Todos os `PlayXxx()` sem parâmetro aparecem no seletor de **UnityEvent**.

### Exemplo no script do boss

```csharp
using UnityEngine;
using PopAdventure.Fase1;

public class DonnaBossExemplo : MonoBehaviour
{
    public GameObject patinsPrefab;
    DNRig rig;

    void Awake() { rig = GetComponentInChildren<DNRig>(); }

    void Start()
    {
        // opcional: use o MESMO relógio de batidas da sua música (devolve a posição em BATIDAS, contínua)
        // DNRig.BeatSource = () => MeuRelogio.PosicaoEmBatidas;
        rig.SkateReleased += SoltarPatins;
        rig.PlayIntro();
        rig.AnimationFinished += anim => { if (anim == DNAnim.Intro) IniciarLuta(); };
    }

    void IniciarLuta() { rig.SetPhase(1); }
    void SoltarPatins() { Instantiate(patinsPrefab, rig.SkateSpawn.position, Quaternion.identity); }

    public void AtaquePatins()   { rig.PlaySkateThrow(); }
    public void AtaquePose()     { rig.PlayPoint(); }
    public void AtaqueHustle()   { rig.PlayHustle(); }
    public void AtaqueGiro()     { rig.PlaySpin(); }
    public void AtaqueDeslize()  { rig.PlayGlide(); }
    public void MudarFase(int f) { rig.SetPhase(f); rig.PlayPhaseChange(); }
    public void LevarDano()      { rig.Hurt(); }
    public void Morrer()         { rig.PlayDie(); }
}
```

**Relógio de batidas.** Sem nada configurado, o rig usa um relógio interno (`bpm` = 120 e `Time`/`dspTime`). Se a sua música já tem um relógio (como o `AudioSettings.dspTime` da sua fase), ligue-o com `DNRig.BeatSource = () => seuRelogio;` (global) ou `rig.BeatSourceOverride = ...` (só esta instância) para a dança ficar **colada na música**. O valor precisa ser a posição em **batidas**, não em segundos.

## 6. Campos do DNRig (Inspector)

| Campo | Padrão | Para quê |
|---|---|---|
| Bpm / Use Dsp Time / Beat Offset Seconds | 120 / off / 0 | relógio interno (só vale se não ligar `BeatSource`) |
| Art Faces Left | off | só se trocar o desenho por um que olhe para a esquerda (as peças atuais olham para a direita no arquivo; quem a vira para a esquerda na tela é o Scale X = -1 do `Visual`, deixe esta caixa desmarcada) |
| Knee Bend Left / Right | 0 | 0 = joelho dobra como no desenho; ±1 força o lado (se algum joelho dobrar ao contrário) |
| Crossfade Seconds | 0.12 | suavização entre animações |
| Skate Speed | 4 | velocidade (u/s) em que ela se inclina o máximo patinando |
| Skate Threshold | 0.3 | velocidade mínima para começar a patinar |
| Motion Source | vazio = pai | objeto que realmente se move (para medir a velocidade) |
| Auto Face / Face Target | off / vazio=Player | vira sozinha para o alvo |
| Skate Spawn | criado pelo construtor | de onde saem os patins |
| Demo Loop | off | toca todas as animações em loop (teste) |

Para **mudar o jeito dos movimentos**: abra `DNMotion.cs`. Cada animação é uma função com números comentados (graus/unidades); `DefaultBeats` define as durações. Nos braços use `Arms(ref p, uL, fL, uR, fR)`: `u` = quanto o ombro levanta (0 = pendurado, 90 = horizontal, 180 = para cima) e `f` = flexão do cotovelo (0 = reto).

## 7. Como funciona (resumo)

- Cada frame o `DNRig` calcula uma **pose** (`DNPose`: ângulos e deslocamentos relativos ao desenho) a partir do **tempo em batidas** e aplica nos Transforms. O repouso é lido da hierarquia no `Awake`.
- Pernas: **IK de 2 ossos** (pé "grudado" onde a pose manda, joelho dobra para a frente). Braços/tronco/cabeça: rotações. O afro balança com atraso (compensa só parte da inclinação da cabeça).
- Transições: *crossfade* a partir da pose congelada. Dano: pose extra somada por cima.
- Giro de diva: gira o `scale.x` do `Rig` (cos) — efeito "papel girando", comum em 2D.

## 8. O que eu fiz nas peças (e limitações)

- Você mandou as peças em posições deslocadas dentro de telas 1200×1200; **realinhei cada uma por correspondência de pixels** (a remontagem bate com o composto quase exatamente: ~470 pixels de diferença em ~230 mil) e depois **espelhei tudo** no arquivo (o `Scale X = -1` do `Visual` devolve a direção original: ela olha para a esquerda na tela).
- O **braço da frente veio inteiro**; cortei no cotovelo em 2 peças (a parte de cima do antebraço continua como um disco de articulação para não abrir buraco ao dobrar).
- **Costura do quadril:** as coxas do desenho só encostavam no tronco; estendi o topo delas por baixo do tronco (cópia de pixels) para não abrir fresta quando o tronco gira. No repouso nada muda.
- **As pernas têm movimento limitado**: boca de sino larga e perna da frente quase esticada. Levantamentos de perna são pequenos; passos longos mostram a boca de sino "varrendo".
- **O afro é uma peça rígida**: balança e pulsa por rotação, não deforma.
- **Braço da frente (ArmR) fica atrás do tronco** (como no desenho): quando ele vai para trás do corpo some parcialmente — por isso o lançamento usa o braço de trás só para equilíbrio.
- **Morte:** ela deita de costas; as bocas de sino abertas fazem o corpo ficar ~0,4 u acima do chão no meio (mãos, afro e barra encostam). O ajuste de altura (`DieDy`) foi calculado medindo os pixels.
- O rig só anima o **corpo**. Deslocamentos, patins (projétil), dano no player e hitboxes são do seu script de boss.
- Nada disso foi aberto num Unity real ainda — o próximo passo combinado: você importa e a gente corrige o que aparecer.

## 9. Problemas comuns

| Sintoma | Solução |
|---|---|
| "DNRig: junta ... não atribuída" | Rode o menu **Criar Donna** de novo, ou no DNRig clique com o botão direito > **Preencher juntas pelos nomes** |
| Peças desalinhadas / espalhadas | A pasta `Art/DonnaRig` precisa estar completa (11 PNGs) e passar pelo menu (ele define o PPU 300 e os pivôs) |
| Ela aparece do tamanho errado | Escale o objeto **Visual**, nunca as juntas |
| Ela olha para a DIREITA em vez de para a esquerda | Confira se o `Visual` está com **Scale X = -1** (o prefab já vem assim). Se o Scale X estiver 1, ponha -1, ou chame `rig.SetFacing(-1)`. Se o objeto-pai do boss também tem Scale X negativo, os dois se cancelam |
| Aparece atrás do cenário | Ajuste **Sorting Group > Order in Layer** no `Visual` (padrão 2) |
| Dança fora do tempo da música | Ligue `DNRig.BeatSource` ao relógio da música (em **batidas**) |
| Um joelho dobra ao contrário | `Knee Bend Left/Right` = +1 ou -1 |
| A animação antiga continua aparecendo | Desative o `Animator` / `SpriteRenderer` antigos do boss (o menu "Colocar" faz isso na raiz selecionada) |
| Nada anima | Veja o Console: se uma junta faltou, o `DNRig` se desliga e diz qual |

## 10. Pré-visualizações

Veja as folhas `1_Idle_Patinacao_Dano.png` ... `4_Fase_Morte.png` e o `Donna_demo.gif` enviados junto (mesma matemática do Unity, renderizada fora dele).
