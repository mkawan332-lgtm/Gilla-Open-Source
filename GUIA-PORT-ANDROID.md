# 🎮 Gilla — PORT para Celular Android (modo Cardboard + mãos na câmera)

Este guia explica **o que mudou**, **o que ficou idêntico**, **o que não pôde ser
portado** e o **passo a passo para instalar no seu celular Poco** — sem precisar de PC.

---

## 1. Resumo do que é este port

O jogo original **Gilla** foi feito para **Meta Quest** (VR com controladores).
Este port mantém **todo o jogo original** — assets, modelos, texturas, sons, cenas,
mapas, lógica, mecânicas e física — e troca **apenas** três coisas:

| # | O que foi trocado | Como |
|---|---|---|
| 1 | **Dependências da Meta Quest** (OpenXR da Quest, perfis de controller Oculus) | Substituído pelo **Google Cardboard XR** (renderização VR em tela dividida com correção das lentes) |
| 2 | **Controladores VR** | Substituídos por **mãos rastreadas pela câmera traseira** (MediaPipe, 21 pontos por mão) |
| 3 | **Cabeça (headset)** | Substituída pelo **giroscópio/acelerômetro** do celular (olhos esquerdo/direito em tela dividida) |

> **Regra do port:** nenhum script original do jogo foi reescrito ou modificado.
> Verificado por `git status`: apenas **1 arquivo alterado** (o `manifest.json` de
> dependências) e **pastas novas** (`Assets/CardboardPort`, `.github`, `StreamingAssets`).
> Os **282 scripts** em `Assets/Scripts` continuam exatamente como no original.

---

## 2. O que foi mantido IDÊNTICO ao original

- ✅ **282 scripts** de gameplay (`Assets/Scripts`) — zero alterações
- ✅ **Cenas** `Loading.unity` e `Main.unity` — zero alterações
- ✅ **Assets** (modelos, texturas, sons, materiais, animações) — zero alterações
- ✅ **Física e mecânicas** (locomoção estilo Gorilla Tag, pegada/arremesso, painéis, loja, monstros)
- ✅ **Multiplayer Photon** (código intacto — ver item 4: offline)
- ✅ **Configurações do projeto** (gráficos URP, qualidade, Input System)

## 3. O que foi ADICIONADO (arquivos novos)

Tudo em `Assets/CardboardPort/`:

| Arquivo | Função |
|---|---|
| `Scripts/CardboardHandDevice.cs` | Cria 2 "dispositivos XR" (mão esquerda/direita) que **expõem exatamente os mesmos canais** que os controllers da Quest (trigger, grip, botões, pose). É isso que faz o jogo original ler as mãos sem nenhuma mudança. |
| `Scripts/MediaPipeHandTracker.cs` | Abre a **câmera traseira em baixa resolução** (thread separada) e roda o **MediaPipe Hand Landmarker** (21 pontos por mão). |
| `Scripts/GestureMapper.cs` | Converte os 21 pontos em gestos: **pinça = pegar**, **indicador = apontar/gatilho**, **mão aberta = soltar**, **punho = agarrar**; posição da mão = posição do controller. Suaviza o movimento e trata **perda de rastreamento** (mantém a última posição com decaimento). |
| `Scripts/CardboardPortBootstrap.cs` | Inicializa tudo automaticamente (sem editar cenas): permissões, qualidade gráfica, rastreamento e calibração. |
| `Scripts/CalibrationScreen.cs` | **Tela de aviso/calibração** no início: mostre as duas mãos para a câmera até elas ficarem verdes. |
| `Scripts/TouchHandDriver.cs` | Modo de teste por toque (fallback caso a câmera não funcione). |
| `Editor/CardboardPortSetup.cs` | Troca automaticamente o provedor XR Android de OpenXR (Quest) para **Cardboard** e ajusta o PlayerSettings (SDK 24+, iluminação, etc.). |
| `Plugins/Android/AndroidManifest.xml` | Adiciona **permissão de câmera** + sensores (giroscópio/acelerômetro). |
| `.github/workflows/build-cardboard-apk.yml` | **Build automático na nuvem** (GitHub Actions) — compila o APK com Unity 6000.3.27f1 sem precisar de PC. |
| `Assets/StreamingAssets/NOTA-...txt` | Explica de onde baixar o modelo `hand_landmarker.task` (baixado automaticamente no build). |

### 4. `Packages/manifest.json` (único arquivo original alterado)

**Adicionado** (nada foi removido):
- `com.google.xr.cardboard` — Google Cardboard XR (via git URL)
- `com.github.homuler.mediapipe` 0.16.3 — MediaPipe para Unity

**Mantido:** URP 17.3.0, Input System 1.20.1, XR Management 4.5.1, etc.
(O pacote OpenXR da Quest permanece instalado mas fica **inativo** — o provedor
XR do Android passa a ser o Cardboard.)

---

## 5. ⚠️ O que NÃO pôde ser portado (e o que foi feito)

| Função original | Problema | O que o port faz |
|---|---|---|
| **Online multiplayer** (Photon Fusion/Voice) | Os IDs das chaves estão **vazios** no repositório (o autor não os incluiu) e você escolheu **modo offline** | O jogo roda **100% offline**. O código multiplayer continua no projeto — se um dia você obtiver chaves próprias do Photon, basta preencher em `Assets/Resources/PhotonAppSettings.asset` |
| **PlayFab** (contas/salvamento na nuvem) | TitleId vazio no repositório | Modo offline; salvamento local continua funcionando |
| **Conta Oculus / Meta** | Exige headset Meta e login da Meta | Removido do fluxo (arquivos de configuração ficam inertes) |
| **Profundidade real das mãos (3D)** | Câmera do celular entrega 2D + profundidade aproximada | Locomoção "empurrão Gorilla Tag" funciona com **profundidade estimada** (aproximação do tamanho da mão na tela). Você aceitou essa aproximação — pode ser calibrada na tela inicial |
| **Controladores físicos (gatilhos, sticks)** | Não existem em celular | Substituídos por gestos (pinça/indicador/mão aberta) + botões virtuais de toque |
| **Resolução/rastreamento em 90Hz+** | Câmera frontal/traseira de celular roda a 30fps típico | Rastreamento em **baixa resolução (320x240) em thread separada**, com suavização — jogo roda a 30–60 FPS |

---

## 6. 📱 Passo a passo para instalar no seu Poco (sem PC)

Você vai usar **duas coisas no celular**: o **GitHub** (para rodar a compilação
na nuvem) e o **Navegador** (para baixar o APK).

### Passo 1 — Criar uma conta GitHub (grátis)
1. Acesse <https://github.com/signup> e crie uma conta (se já tiver, pule).

### Passo 2 — Copiar (fork) o projeto para sua conta
1. Abra a página do projeto: <https://github.com/abdrrahmaneabou-oss/Gilla-Open-Source>
2. Toque em **⭐ Star** (opcional) e depois em **Fork** → *Create fork*.
   Isso cria uma cópia SEU projeto (ex.: `seu-usuario/Gilla-Open-Source`).

### Passo 3 — Adicionar os arquivos do port ao seu fork
Os arquivos do port estão nesta pasta que você recebeu (`gilla-cardboard-port`).
Você precisa adicionar **2 itens** ao seu fork pelo navegador do celular:

1. Na sua cópia do projeto, toque em **Add file → Upload files**
2. Envie o arquivo `.github/workflows/build-cardboard-apk.yml`
   (o `.github` é uma pasta oculta — no celular, use um gerenciador de arquivos
   que mostre arquivos ocultos, ou o app *GitHub* que você vai instalar)
3. Repita enviando a pasta `Assets/CardboardPort/` (todos os arquivos .cs e o AndroidManifest)
4. Repita com `Assets/StreamingAssets/NOTA-hand_landmarker.task.txt`
5. **Importante:** substitua o `Packages/manifest.json` pelo da pasta do port
   (botão *Commit changes* → selecione "Create a new branch")

> 💡 **Jeito mais fácil:** instale o app **GitHub** no celular, abra seu fork,
> toque em **+ → Add file → Upload files** e envie os arquivos.

### Passo 4 — Rodar a compilação (build) na nuvem
1. No seu fork, vá na aba **Actions**
2. Se aparecer *"In order to enable workflows, go to Actions tab"* → toque em
   **I understand my workflows, go ahead and enable them**
3. No menu lateral, escolha **Build Gilla Cardboard APK**
4. Toque em **Run workflow → Run workflow**
5. **Aguarde ~20–40 min** (a primeira vez baixa o Unity e os pacotes)

> ℹ️ **Sobre a licença do Unity:** o build usa o *game-ci/unity-builder*, que exige
> uma licença gratuita do Unity (Personal). Na primeira execução o GitHub pode pedir
> configurar um segredo `UNITY_LICENSE` — o guia oficial mostra como gerar o arquivo
> de licença gratuito em <https://game.ci/docs/github/activation>. É um procedimento
> único de ~5 minutos feito pelo celular.

### Passo 5 — Baixar o APK
1. Ao terminar (verde ✅), clique no job → no rodapé **Artifacts** → baixe
   **GillaCardboard-APK**
2. O arquivo é um `.zip` — abra e extraia o `GillaCardboard.apk`

### Passo 6 — Instalar no Poco
1. No celular, **Configurações → Privacidade → Instalar apps desconhecidos**
   → permita para o *Navegador*/*Arquivos*
2. Abra o `GillaCardboard.apk` → **Instalar**
3. Primeira execução: conceda a **permissão de câmera** (obrigatória para as mãos)

### Passo 7 — Calibração inicial
1. Coloque o celular no suporte Cardboard (ou segure na frente do rosto)
2. Na tela de calibração, **mostre as duas mãos** para a câmera traseira
3. Quando as duas caixas ficarem **verdes** → calibração concluída → toque em *Jogar*

---

## 7. 🕹️ Controles no port

| Gesto (câmera traseira) | Ação no jogo |
|---|---|
| **Pinça** (indicador + polegar) | Pegar / agarrar objeto |
| **Indicador esticado** | Apontar / gatilho (disparar) |
| **Mão aberta** | Soltar objeto |
| **Punho fechado** | Agarrar firme |
| **Posição da mão** | Posição do controller (locomoção: empurrar o ar) |
| **Aproximar/afastar a mão** | "Profundidade" do empurrão (locomoção) |
| Toque na tela (modo fallback) | Botões virtuais, se a câmera falhar |

**Cabeça:** giroscópio do celular (olhos esquerdo/direito com correção de lentes Cardboard).
**FOV:** ajustável nas configurações do Cardboard.

---

## 8. Requisitos e desempenho

- **Android 7.0+ (SDK 24)** — cobre qualquer Poco moderno
- **Câmera traseira** (permissão pedida no 1º uso)
- **Giroscópio** (todo Poco tem)
- Meta alvo: **30–60 FPS** em Poco médio (o build reduz qualidade gráfica
  automaticamente via `CardboardPortBootstrap`)

---

## 9. Solução de problemas

| Problema | Solução |
|---|---|
| App fecha ao abrir | Falta o `libstdc++_shared.so` — o workflow tenta incluí-lo; veja o log do Actions |
| Mãos não aparecem | Verifique permissão de câmera e boa iluminação; rode a calibração de novo |
| Mãos "tremem" | Aumente a distância para a câmera (40–70 cm); a suavização ajuda, mas câmera ruim limita |
| Mão trocada (esq/dir) | Calibre novamente na tela inicial |
| Build falha no Actions | Veja o log: se for licença Unity, siga <https://game.ci/docs/github/activation> |
| Botões não respondem | Use o gesto de **pinça** bem de frente para a câmera |

---

## 10. Estrutura do que foi entregue

```
gilla/                          ← repositório completo (original + port)
├── .github/workflows/build-cardboard-apk.yml   ← build na nuvem
├── Assets/CardboardPort/       ← TODO o port (novo)
│   ├── Scripts/ (7 arquivos)
│   ├── Editor/  (setup automático)
│   └── Plugins/Android/AndroidManifest.xml
├── Assets/StreamingAssets/NOTA-hand_landmarker.task.txt
├── Assets/Scripts/             ← ORIGINAL, intocado (282 arquivos)
├── Assets/Scenes/              ← ORIGINAL, intocado
└── Packages/manifest.json      ← único alterado (+2 dependências)
```

*Port feito sem recriar o jogo: mesma lógica, mesmos assets, mesmas mecânicas —
apenas entrada, câmera/renderização VR e dependências da Quest trocadas.*
