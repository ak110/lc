param(
    [Parameter(Mandatory = $true)]
    [string]$Dotnet
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Invoke-NativeCommand {
    param(
        [Parameter(Mandatory = $true)]
        [scriptblock]$Command,
        [int[]]$AllowedExitCodes = @(0)
    )

    & $Command
    $exitCode = $LASTEXITCODE
    if ($exitCode -notin $AllowedExitCodes) {
        throw "外部コマンド「$($Command.ToString().Trim())」が終了コード $exitCode で失敗した。直前に出力されたエラーを確認して原因を取り除き、mise run updateを再実行する。"
    }
}

# dotnet package updateは更新対象がない場合に終了コード2を返す。
Invoke-NativeCommand -AllowedExitCodes @(0, 2) -Command { & $Dotnet package update --project Launcher.sln }
# pnpm self-updateはpackageManagerとpnpm-lock.yaml先頭のバージョン情報を同時に更新する。
Invoke-NativeCommand -Command { & pnpm self-update }
Invoke-NativeCommand -Command { & pnpm update --latest }

$originalGithubToken = [Environment]::GetEnvironmentVariable('GITHUB_TOKEN', 'Process')
$githubToken = ((Invoke-NativeCommand -Command { & gh auth token }) -join [Environment]::NewLine).Trim()
if ([string]::IsNullOrWhiteSpace($githubToken)) {
    throw 'gh auth tokenが空文字列を返したため、pinactを実行できない。gh auth loginでGitHubへログインしてから、mise run updateを再実行する。'
}

try {
    [Environment]::SetEnvironmentVariable('GITHUB_TOKEN', $githubToken, 'Process')
    Invoke-NativeCommand -Command { & pinact run --update --min-age=1 }
}
finally {
    [Environment]::SetEnvironmentVariable('GITHUB_TOKEN', $originalGithubToken, 'Process')
}
