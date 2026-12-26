import io
import subprocess
import sys


def main() -> None:
    # Windowsで出力をパイプにすると、既定の文字コードで日本語を出力できない環境がある。 pyfltr: allow-comment
    if isinstance(sys.stdout, io.TextIOWrapper):
        sys.stdout.reconfigure(encoding="utf-8")
    hooks = subprocess.run(
        ["git", "config", "--get", "core.hooksPath"],
        check=False,
        stdout=subprocess.DEVNULL,
    )
    if hooks.returncode == 0:
        print(
            "core.hooksPathが設定済みのため、Gitの設定とフックは変更しません。"
            "コミット前にmise run testを実行してください。"
        )
        return
    if hooks.returncode != 1:
        hooks.check_returncode()
    subprocess.run(["prek", "install", "-c", ".pre-commit-config.yaml"], check=True)
    subprocess.run(
        ["git", "config", "--local", "commit.template", ".gitmessage"], check=True
    )


if __name__ == "__main__":
    main()
