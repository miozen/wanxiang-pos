# HANDOFF.md — 交接状态快照

> 简明快照，不复制完整汇报。详细复核与收敛方案见 `docs/MIGRATION_REVIEW.md`。

**快照时间**：2026-11-30（P0.2 审查复核、环境收口与迁移方案收敛结束）
**当前任务**：P0.2「旧版系统基线审查复核、环境收口与迁移方案收敛」— 已完成
**下一候选任务**：P0.3「关键技术验证（PoC）与最终方案确认」— 待用户审核确认，本轮不自动开始

## 环境（已收口）

- Windows 11 IoT 企业版 LTSC（Build 26100）；统一使用 PowerShell 7（实测 `pwsh 7.7.0`），脚本已添加 `#Requires -Version 7.0` 并规范为 UTF-8 BOM + CRLF
- .NET SDK `10.0.404`（`global.json` 固定），另装 `9.0.321`；WPF 模板可用；NuGet `nuget.org` 已启用
- `WANXIANG_PROJECT_ROOT`、`WANXIANG_LEGACY_ROOT`、`WANXIANG_DATA_ROOT` 已持久化写入 `HKCU:\Environment` 并同步至当前进程；`D:\30_Data\WanxiangPOS-Dev`（含 `dev/test/migration/backup/logs`）已创建、可写且与源码仓隔离
- `origin` remote 已修正为 `ssh://git@ssh.github.com/miozen/wanxiang-pos.git`；`ssh -G ssh.github.com` 生效 `Port 443`、`User git`、`IdentityFile ~/.ssh/id_ed25519_github`；`ssh -T` 与 `git ls-remote origin` 验证通过
- **Git 用户身份**：实测 Windows 全局/系统/本地 Git 配置与环境变量均未设置 `user.name`/`user.email`（跨 pwsh 与 Git Bash 一致），按规则未擅自修改全局配置；检查脚本已改进为准确检测来源并输出警告
- **可选工具（nvm / Node.js）**：已安装 `Author Software\nvm` `v2.1.0-beta.17`，当前默认托管 Node `v22.23.5` 与 npm `10.9.9`（`NVM_HOME\...\.nodejs`）；暂不作为 WPF 正式运行依赖
- 环境检查：`pwsh` 点源初始化后 `Test-DevEnvironment.ps1` 结果为 **通过 21 / 失败 0 / 警告 1（Git 用户身份）/ 未验证 0 / 不适用 0**，退出码 0；PS 5.1 触发版本拦截退出码 1

## 仓库

- 新版：分支 `dev`，P0.2 收口修改提交并经 SSH 443 推送至 `origin/dev`（具体 SHA 以 `git log -1 --format=%H` 为准）；尚未创建正式业务工程
- 旧版：分支 `main`，HEAD `af946b899dfb7546b9cf836fd9b4aab0dde02081`，工作区干净；全程严格只读，未修改任何文件
- GitHub 仓库默认分支仍为 `master`，待人工改为 `main`（D-007）

## 本轮核心产出

- 脚本与文档：`scripts/Initialize-DevEnvironment.ps1`、`scripts/Test-DevEnvironment.ps1`、`README.md`、`docs/MIGRATION_REVIEW.md`、`docs/DECISIONS.md`（追加 D-009~D-011）、`docs/CURRENT_PLAN.md`、`docs/HANDOFF.md`
- 复核修正：确认 D-01（找零覆盖）、D-03（部分退升级全退不清零）、D-05（充值发券红冲 `voidRecharge` 盲删）为真实缺陷；D-02、D-04 为边界/一致性风险；修正 `INV-10` 区分结算回放 vs 退款防重拒绝（`POS_REFUND_REPEAT`） vs 权益账本幂等；修正券 `EXPIRED` 预留枚举、财务快照写入方与云端同步状态判断
- 方案收敛：确定 `.NET 10 + WPF + MVVM + SQLite + EF Core` 单店模块化单体方向、定点整数与 `AwayFromZero` 舍入原则、旧备份 SQL 直接解析优先评估原则（方案 A）、P0~P7 总体顺序及 P0.3 三项 PoC 验证范围

## 待用户确认 / 遗留事项

- 用户自行配置 Windows 全局 Git `user.name` / `user.email`，并在 GitHub 改默认分支为 `main`
- 确认缺陷 D-01 ~ D-05 在新版的修复/业务口径，以及云端 Telegram 查询保留与脱敏旧备份样本提供
- 授权后方启动 P0.3 关键技术验证（PoC），之后再建立正式 `ARCHITECTURE.md` 与 `MIGRATION_CONTRACT.md`
