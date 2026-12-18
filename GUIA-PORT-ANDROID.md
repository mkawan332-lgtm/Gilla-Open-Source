# 🎮 Gilla — PORT para Celular Android (modo Cardboard + mãos na câmera)

Este guia explica **o que mudou**, **o que ficou idêntico**, **o que não pôde ser
portado** e o **passo a passo para instalar no seu celular Poco** — sem precisar de PC.

---

## 1. Resumo do que é este port

O jogo original **Gilla** foi feito para **Meta Quest** (VR com controladores).
Este port mantém **todo o jogo original** — assets, modelos, texturas, sons, cenas,
mapas, lógica, mecânicas e física — e troca **apenas** o necessário para Android:

| # | O que foi trocado | Como |
|---|---|---|
| 1 | **Dependências da Meta Quest** (provider OpenXR da Quest) | Substituído pelo **Google Cardboard XR** (renderização VR em tela dividida com correção das lentes + giroscópio do celular para a cabeça) |
| 2 | **Controladores VR** | Substituídos por **mãos rastreadas pela câmera traseira** (MediaPipe Hands, 21 pontos por mão) |
| 3 | **Leitura de entrada** (~36 scripts originais chamavam `InputDevices.GetDeviceAtXRNode`) | As chamadas passaram a responder pelo **shim `PortInput`** do port — a *lógica* de cada script original não foi alterada, só a *fonte* dos dados de entrada (ver seção 4) |

---

## 2. O que foi mantido IDÊNTICO ao original

- ✅ **Cenas** (`Loading.unity`, `Main.unity`) — zero alterações
- ✅ **Assets** (modelos, texturas, sons, materiais, animações, mapas) — zero alterações
- ✅ **Lógica de gameplay e física** — os 282 scripts originais continuam com a
  mesma lógica; nos 36 que liam entrada XR, apenas a *chamada de leitura* foi
  redirecionada ao shim (nenhuma condição, animação, dano ou regra mudou)
- ✅ **Multiplayer Photon / PlayFab** — código intacto (roda em modo offline
  por decisão do port; chaves vazias)
- ✅ **Configurações do projeto** (URP, qualidade, Input System)

---

## 3. O que foi ADICIONADO (arquivos novos do port)

Tudo em `Assets/CardboardPort/`:

| Arquivo | Função |
|---|---|
| `Scripts/PortInput.cs` | **Shim de entrada**: `PortInputDevice`/`PortInputDevices` com a mesma API do `InputDevices` legado. Cabeça repassa ao Cardboard (funciona nativo); mãos são servidas pelo estado do port |
| `Scripts/MediaPipeHandTracker.cs` | Câmera traseira (640×480@30) → MediaPipe HandLandmarker (LIVE_STREAM, CPU, thread do plugin) → 21 pontos por mão, com rotação de imagem e correção de lado (esq/dir) |
| `Scripts/GestureMapper.cs` | Pontos → pose no espaço do rig (composta com a cabeça) + gestos → botões; suavização e tratamento de perda de rastreamento |
| `Scripts/TouchHandDriver.cs` | Modo alternativo de teste por toque (desligado no modo câmera) |
| `Scripts/CalibrationScreen.cs` | Tela de calibração/aviso inicial |
| `Scripts/CardboardPortBootstrap.cs` | Auto-inicialização: permissão de câmera, 60 FPS, liga rastreamento + calibração |
| `Editor/CardboardPortSetup.cs` | No build: garante provider XR = Cardboard e ARM64 (minSdk fica 29 do projeto — Cardboard exige ≥ 26) |
| `Plugins/Android/AndroidManifest.xml` | Permissão de câmera + config Android |
| `.github/workflows/build-cardboard-apk.yml` | Build automático do APK no GitHub Actions |

Também novos no projeto:
- `Assets/MonoBehaviour/CardboardLoader.asset` + `m_Loaders` do Android apontando
  para ele (provider XR = **Cardboard**, OpenXR removido da lista)
- `Packages/com.github.homuler.mediapipe/` embutido no CI (tarball oficial v0.16.3,
  com DLLs) + modelo `hand_landmarker.task` em `StreamingAssets`

---

## 4. O que foi MODIFICADO nos arquivos originais (lista exata)

### 4.1 `Packages/manifest.json`
Dependências: Google Cardboard (git v1.36.0), MediaPipe removido do git (embutido
no CI), Meta XR Platform mantido só para os scripts `GillaMeta`/`GillaPurchases`
compilarem (offline).

### 4.2 36 scripts de `Assets/Scripts` — APENAS redirecionamento de entrada
Cada ponto que lia `InputDevices.GetDeviceAtXRNode(...)` / `InputDevice` agora
aponta para `CardboardPort.PortInputDevices` / `CardboardPort.PortInputDevice`.
A superfície usada (`isValid`, `TryGetFeatureValue` de isTracked/trigger/grip/
botões/pose, `SendHapticImpulse`, `GetDevicesWithCharacteristics`) é idêntica.
Nenhuma outra linha foi tocada:

```
CosmeticTerminal.cs          DesktopTestRig.cs        DismemberGroup.cs
GillaBearTrap.cs             GillaBlast.cs            GillaDoorButton.cs
GillaDynamite.cs             GillaGlass.cs            GillaHands.cs
GillaHands.part2.cs          GillaHeadlamp.cs         GillaKeycardReader.cs
GillaModeButton.cs           GillaMusicPanel.cs       GillaPickaxe.part3.cs
GillaPickaxe.part4.cs        GillaPickaxe.part5.cs    GillaSticks.cs
GillaToys.cs                 HandFeedback.cs          HandPoser.cs
KillCam.part2.cs             ModMenu.part4.cs         ModMenu.part5.cs
MonsterAnimEvents.cs         MonsterPlayer.cs         MonsterPlayer.part2.cs
MonsterPlayer.part3.cs       MonsterPlayer.part5.cs   MonsterPlayer.part6.cs
PressKey.cs                  ScrollDrum.cs            ShopStand.cs
SoulScythe.cs                TrackedPose.cs           TryOnTube.cs
```

Exemplo (TrackedPose — quem move a cabeça e as mãos no rig):
antes `InputDevices.GetDeviceAtXRNode(node)`, agora
`CardboardPort.PortInputDevices.GetDeviceAtXRNode(node)` — mesma lógica,
mesmos valores (cabeça real via Cardboard; mãos via MediaPipe).

---

## 5. O que NÃO pôde ser portado (e o que foi feito)

| Item original | Situação |
|---|---|
| **Vibração (haptics) dos controladores** | ❌ Celular não tem motor por canal XR — `SendHapticImpulse` vira no-op (não quebra nada; só não vibra) |
| **Thumbstick / Snap-turn** | ⚠️ Sem controlador físico. O giro é feito virando a cabeça (celular). Locomoção = braços (estilo Gorilla Tag), como você escolheu |
| **Profundidade real das mãos** | ⚠️ A câmera é 2D: a distância é **estimada** (aceito no escopo). Pinça/posição funcionam, mas sem centímetros exatos |
| **Multiplayer online / loja real** | ⚠️ Mantidos no código, mas **offline** (chaves vazias — decisão sua) |
| **Serviços Meta (conta Oculus)** | ⚠️ Código mantido só para compilar; não é usado no celular |

---

## 6. Gestos (mapeamento pedido)

| Gesto | Ação no jogo |
|---|---|
| ✊ **Pinça** (polegar + indicador) | **Grip = pegar/agarrar** (e gatilho, para interações que usam trigger) |
| ☝️ **Indicador apontado** (demais fechados) | **Trigger = gatilho / usar / atacar** |
| 🤚 **Mão aberta** | **Soltar** (grip/trigger = 0) |
| ✊ **Punho fechado** | Grip também (pegada alternativa) |
| 🤏 Pinça com médio / anelar | Botão primário / secundário |
| **Posição da mão na tela** | Posição do "controller" no mundo (acompanha o giro da cabeça) |

---

## 7. Instalar no seu celular Poco (sem PC)

1. Baixe o arquivo **`GillaCardboard.apk`** do Google Drive (link que foi enviado).
2. No celular, abra o arquivo baixado. O Android vai pedir **"permitir instalar
   de fontes desconhecidas"** para o navegador/Drive — permita.
3. Instale. (Tamanho ≈ 443 MB — é o jogo inteiro com os assets.)
4. Na primeira abertura:
   - **Permita o acesso à câmera** (obrigatório — é ela que vê suas mãos);
   - Coloque o celular no suporte Cardboard/visor;
   - Espere a tela de calibração, olhe à frente com as mãos visíveis e confirme.
5. Para jogar: mãos à vista da câmera traseira, a ~30–60 cm do rosto/visor.

---

## 8. Limitações conhecidas e ajustes finos

- **Mãos trocadas / imagem rotacionada:** os parâmetros `swapHandedness` e
  `rotateImage` em `MediaPipeHandTracker` corrigem isso (já vêm nos valores
  corretos para câmera traseira em retrato).
- **Alcance/altura das mãos:** ajustar `reachX`, `reachY`, `baseForward`,
  `zScale` em `GestureMapper`.
- **Suavização:** campo `smoothing` (maior = mais suave; menor = mais rápido).
- **Perda de rastreamento:** a mão "estaciona" no peito após ~1,5 s sem
  detecção (regra original do jogo) e volta quando a câmera vê a mão.
- **Desempenho:** alvo 60 FPS, escala de render 0.85 (Poco médio). Se travar,
  baixe `renderScale`/`targetFrameRate` no `CardboardPortBootstrap`.

---

## 9. Como o APK é gerado (para futuras atualizações)

Build automático no GitHub Actions do repositório
`mkawan332-lgtm/Gilla-Open-Source` → workflow **Build Gilla Cardboard APK** →
artefato **`GillaCardboard-APK`**. Quem mexe no GitHub/CI sou eu (o assistente);
você só recebe o `.apk` pronto para baixar e instalar.

Etapas do CI: checkout → aplica arquivos do port → manifest → instala MediaPipe
(tarball oficial com DLLs) → baixa o modelo → libstdc++ → compila com
Unity 6000.3.27f1 (IL2CPP, ARM64, minSdk 29 — exigência do SDK Cardboard ≥ 26) → publica o APK.
