# Dist/ —— 直连包分发说明

测试者客户端已切换为**公网直连**（不再使用 WireGuard VPN、不再一人一份 `.conf`、不再要求安装隧道服务）。
运维面（SSH 与 Room GM `9101`）仍保留 WireGuard 隧道隔离。

## 一键打包分发（全员共用同一份 zip）

```powershell
# 1) 出 release 通道客户端
python Scripts/build/build-player.py --profile BuildProfiles/windows-x64-release.local.json

# 2) 打包为直连分发压缩包（自动剔除 *_DoNotShip，并写入公网 Meta 地址与可选测试邀请码）
python Scripts/build/package-release.py --server-url https://<你的公网域名或IP>:5000 --invite-code <测试邀请码>
```

产物落 `BuildOut/Dist/LiteGame-<YYYYMMDD>-<BuildHash8>.zip`。

## 发给测试者的话

1. 解压压缩包到任意无空格路径；
2. 直接双击 `Test.exe` 即可登录开房（无需装 VPN 或任何脚本）。
