<#
.SYNOPSIS
  Gera o APK de release e publica a atualização na pasta do Google Drive para computador.
.DESCRIPTION
  Copia o APK por cima de PDFStudio.apk e grava versao.json (versão, código, ID do APK, SHA-256, tamanho, notas).
  Sobrescrever mantém o ID e o link dos arquivos no Drive. Veja docs/atualizacao.md.
.PARAMETER PastaDrive
  Pasta sincronizada do Drive que guarda PDFStudio.apk e versao.json.
.PARAMETER ApkLink
  Link de compartilhamento (ou só o ID) do PDFStudio.apk no Drive. Se omitido, usa o que já está no versao.json.
.PARAMETER Notas
  Texto curto do que mudou, mostrado no aviso de atualização.
#>
param(
    [string]$PastaDrive = 'G:\Meu Drive\PDFStudio-atualizacao',
    [string]$ApkLink = '',
    [string]$Notas = ''
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $raiz 'PDFStudio.Mobile\PDFStudio.Mobile.csproj'

function Extrair-Id([string]$texto) {
    $t = $texto.Trim()
    if ($t -match '/file/d/([A-Za-z0-9_-]{10,128})') { return $Matches[1] }
    if ($t -match '[?&]id=([A-Za-z0-9_-]{10,128})') { return $Matches[1] }
    if ($t -match '^[A-Za-z0-9_-]{10,128}$') { return $t }
    return $null
}

if (-not (Test-Path -LiteralPath $PastaDrive)) {
    throw "A pasta '$PastaDrive' não existe. Crie-a no Google Drive para computador ou passe -PastaDrive."
}

# versão que está no projeto (este script não altera o csproj)
[xml]$projeto = Get-Content -Raw -LiteralPath $csproj
$versao = ($projeto.Project.PropertyGroup.ApplicationDisplayVersion | Where-Object { $_ } | Select-Object -First 1)
$codigoTexto = ($projeto.Project.PropertyGroup.ApplicationVersion | Where-Object { $_ } | Select-Object -First 1)
if (-not $versao -or -not $codigoTexto) { throw 'Não achei ApplicationDisplayVersion/ApplicationVersion no csproj.' }
$codigo = [int]$codigoTexto

$arquivoVersao = Join-Path $PastaDrive 'versao.json'
$arquivoApk = Join-Path $PastaDrive 'PDFStudio.apk'

$idApk = $null
if (Test-Path -LiteralPath $arquivoVersao) {
    $atual = Get-Content -Raw -Encoding UTF8 -LiteralPath $arquivoVersao | ConvertFrom-Json
    if ($atual.codigo -and [int]$atual.codigo -ge $codigo) {
        Write-Warning "O código da versão no projeto ($codigo) não é maior que o publicado ($($atual.codigo)). Aumente ApplicationVersion e ApplicationDisplayVersion no csproj e rode de novo."
        return
    }
    if ($atual.apk) { $idApk = [string]$atual.apk }
}
if ($ApkLink) {
    $idApk = Extrair-Id $ApkLink
    if (-not $idApk) { throw "Não consegui achar o ID em '$ApkLink'. Use o link de compartilhamento do PDFStudio.apk." }
}

# gera o APK assinado
$saida = Join-Path $raiz 'artifacts\apk-publicar'
if (Test-Path -LiteralPath $saida) { Remove-Item -Recurse -Force -LiteralPath $saida }
dotnet publish $csproj -c Release -f net10.0-android -p:AndroidPackageFormat=apk -o $saida
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish falhou.' }
$gerado = Get-ChildItem -LiteralPath $saida -Filter '*-Signed.apk' | Select-Object -First 1
if (-not $gerado) { throw "Não achei o arquivo *-Signed.apk em '$saida'." }

Copy-Item -LiteralPath $gerado.FullName -Destination $arquivoApk -Force
$sha = (Get-FileHash -LiteralPath $arquivoApk -Algorithm SHA256).Hash.ToLowerInvariant()
$tamanho = (Get-Item -LiteralPath $arquivoApk).Length

if (-not $idApk) {
    Write-Host ''
    Write-Host "O APK foi copiado para '$arquivoApk'."
    Write-Host 'Falta o ID dele no Drive (só na primeira vez):'
    Write-Host '  1. Espere o Google Drive terminar de sincronizar.'
    Write-Host '  2. No site do Drive, clique com o botão direito em PDFStudio.apk > Compartilhar > "Qualquer pessoa com o link" (Leitor).'
    Write-Host '  3. Copie o link e rode de novo:  .\scripts\publicar-atualizacao.ps1 -ApkLink "<link copiado>"'
    return
}

$manifesto = [ordered]@{
    versao   = [string]$versao
    codigo   = $codigo
    apk      = $idApk
    sha256   = $sha
    tamanho  = [long]$tamanho
    notas    = $Notas
}
$json = $manifesto | ConvertTo-Json
[System.IO.File]::WriteAllText($arquivoVersao, $json, (New-Object System.Text.UTF8Encoding($false)))

Write-Host ''
Write-Host "Publicado: versão $versao (código $codigo), $tamanho bytes."
Write-Host "Arquivos em '$PastaDrive'. Espere o Drive sincronizar antes de testar no celular."
