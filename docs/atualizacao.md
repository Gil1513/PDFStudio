# Atualização do app pelo Google Drive

O app procura uma versão nova num arquivo `versao.json` guardado numa pasta pública do Google Drive, baixa o
`PDFStudio.apk` de lá e abre o instalador do Android (a pessoa só confirma).

## Configurar pela primeira vez

1. No Google Drive, crie uma pasta (por exemplo `PDFStudio-atualizacao`) dentro da pasta sincronizada do Drive para computador.
2. Rode `scripts\publicar-atualizacao.ps1`. Na primeira vez ele copia o `PDFStudio.apk` para a pasta e pede o link dele.
3. No site do Drive, compartilhe o `PDFStudio.apk` como "Qualquer pessoa com o link" (Leitor), copie o link e rode de novo com `-ApkLink "<link>"`. O script grava o `versao.json`.
4. Compartilhe o `versao.json` do mesmo jeito. O ID dele fica no link (`/file/d/<ID>/view`).
5. Cole esse ID em `FonteDaAtualizacao.ManifestoId` (`PDFStudio.Mobile/Services/Atualizacao/FonteDaAtualizacao.cs`) e gere o app de novo. Esta versão precisa ser instalada à mão uma vez; as seguintes chegam pelo próprio app.

Enquanto o ID estiver vazio, o app mostra "Atualizações ainda não configuradas."

## Publicar uma versão

1. Aumente `ApplicationVersion` (número inteiro, sempre maior que o anterior) e `ApplicationDisplayVersion` em `PDFStudio.Mobile/PDFStudio.Mobile.csproj`.
2. Rode `.\scripts\publicar-atualizacao.ps1 -Notas "O que mudou"`. Ele gera o APK de release, copia por cima de `PDFStudio.apk`, calcula o SHA-256 e grava o `versao.json`. Sobrescrever mantém o ID e o link.
3. Espere o Google Drive terminar de sincronizar.

No celular, em Configurações > Atualizações, "Procurar atualização" mostra a versão nova. O app também procura sozinho ao abrir, no máximo a cada 12 horas (dá para desligar ali).

## Atenção: chave de assinatura

O Android só aceita atualizar um app se o APK novo for assinado com a mesma chave do instalado. Todas as versões
precisam usar a mesma chave. Hoje é a chave de depuração do computador de quem gera o app: faça uma cópia de
segurança dela (arquivo `%LOCALAPPDATA%\Xamarin\Mono for Android\debug.keystore`, senha padrão `android`), guardada
fora do repositório e fora da pasta pública do Drive. Sem ela, quem já instalou o app terá de
desinstalar antes de instalar uma versão assinada com outra chave.
