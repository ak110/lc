Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Invoke-Mise {
    & mise @args
    if ($LASTEXITCODE -ne 0) {
        throw "mise $args が終了コード $LASTEXITCODE で失敗した。出力にあるツールの導入または解決の問題を直して再実行する。"
    }
}

Invoke-Mise install dotnet uv
$dotnet = Invoke-Mise which dotnet
$uvx = Invoke-Mise which uvx
$expectedSdk = Invoke-Mise current dotnet
$uvVersion = Invoke-Mise current uv

# pyfltrが起動する子プロセスにもmise管理のdotnetを選ばせる。
$env:Path = "$(Split-Path -Parent $dotnet);$env:Path"
$selector = Join-Path $PWD.Path 'global.json'
$createdSelector = $false
try {
    $sdk = & $dotnet --version
    if ($LASTEXITCODE -ne 0) {
        throw "mise管理の $dotnet で .NET SDK の版を確認できない。必要な版は $expectedSdk。"
    }
    if ($sdk -ne $expectedSdk) {
        # 同じホストに複数のSDKがあるときも、一時checkoutではmiseが選んだ版に固定する。
        $config = @{ sdk = @{ version = $expectedSdk; rollForward = 'disable' } } | ConvertTo-Json -Compress
        $file = [IO.File]::Open($selector, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        $createdSelector = $true
        try {
            $bytes = [Text.Encoding]::UTF8.GetBytes($config)
            $file.Write($bytes, 0, $bytes.Length)
        } finally {
            $file.Dispose()
        }
        $sdk = & $dotnet --version
        if ($LASTEXITCODE -ne 0 -or $sdk -ne $expectedSdk) {
            throw "一時checkoutで .NET SDK $expectedSdk を選べない。mise管理の $dotnet が返した版: '$sdk'。"
        }
    }
    Write-Output ".NET SDK $sdk ($dotnet); uv $uvVersion ($uvx)"

    $env:LC_CHECK_UPDATE_BOUNDARIES = '1'
    $env:LC_UPDATER_BOUNDARIES_DIRECT = '1'
    & $uvx --exclude-newer-package pyfltr=false pyfltr run --commands=dotnet-test '--dotnet-test-args=--filter FullyQualifiedName~UpdatePerformerTests'
    $exitCode = $LASTEXITCODE
} finally {
    if ($createdSelector) {
        Remove-Item -LiteralPath $selector
    }
}
exit $exitCode
