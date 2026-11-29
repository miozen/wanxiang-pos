# DECISIONS.md — 已确认决策记录

> 仅记录**已确认**的决策。未确认的设想不要写进来。
> 每条决策包含：编号、决策内容、依据/背景、状态、确认时间。

---

## D-001 — 分支模型：main 稳定 + dev 开发
- 决策：`main` 作为稳定分支，`dev` 作为开发分支。
- 依据：用户第一轮指令明确建议。
- 状态：已确认（2026-11-29）。

## D-002 — Git remote 使用 SSH over 443
- 决策：remote 使用 `ssh://git@ssh.github.com/miozen/wanxiang-pos.git`，通过 `~/.ssh/config` 中 `Host ssh.github.com`（Port 443, User git）实现；不使用 HTTPS remote。
- 依据：用户第一轮指令；现有 `id_ed25519` 密钥已可认证，无需生成新密钥。
- 状态：已确认并验证（2026-11-29）。

## D-003 — 源码仓库与开发数据目录隔离
- 决策：数据统一放 `D:\30_Data\WanxiangPOS-Dev`（含 dev/test/migration/backup/logs），不纳入源码仓库。
- 依据：用户第一轮指令；防止业务数据与构建产物误提交。
- 状态：已确认（2026-11-29）。

## D-004 — .NET SDK 固定为 10.0.404
- 决策：`global.json` 固定 `version: 10.0.404`，`rollForward: latestPatch`。
- 依据：本机实际安装 SDK 为 10.0.404；WPF 模板与 WindowsDesktop.App 10.0.15 可用。
- 状态：已确认（2026-11-29）。

## D-005 — 旧版项目严格只读
- 决策：不对 `D:\20_Projects\wanxiang-pos\money-pos` 做任何写入；本轮不审查其业务源码、不做迁移设计。
- 依据：用户第一轮指令。
- 状态：已确认（2026-11-29）。

## D-006 — 本轮工具链边界
- 决策：不安装/升级任何工具链；不创建 Node 工程、不安装 npm 包；未检测到 nvm，不引入第二套 nvm，不改变默认 Node 版本。
- 依据：用户第一轮指令 + 实测未发现 nvm。
- 状态：已确认（2026-11-29）。

## D-007 — GitHub 仓库默认分支为 main
- 事实：远程仓库初始默认分支为 `master`；本地建立 `main`（稳定）与 `dev`（开发）。
- 决策：采用 `main` 作为稳定分支，不保留 `master` 作为第二稳定分支。
- 结果：2026-11-30 经 GitHub API 确认 `default_branch: main`，远程 `HEAD` 指向 `refs/heads/main`。
- 状态：已完成（2026-11-30）。

## D-008 — 推送权限问题的定位与解决
- 事实：`git push` 曾返回 `Permission to miozen/wanxiang-pos.git denied to deploy key`（退出码 128）。
  根因不是 SSH 443 通道，而是 `~/.ssh/id_ed25519` 当时被 GitHub 识别为 `money-pos` 的 deploy key——
  `ssh -T ssh.github.com` 返回 `Hi miozen/money-pos!`，而账号密钥应返回 `Hi miozen!`。
  GitHub 官方规则：deploy key 只授权单个仓库，不可跨仓库复用。
- 决策：遵守“不自动生成新密钥、不改用 HTTPS remote、不 force push”，停止推送并报告用户。
- 结果：2026-11-30 用户修正为账号级 SSH key 后，`ssh -T ssh.github.com` 返回 `Hi miozen!`；
  `git push -u origin main` 与 `git push -u origin dev` 均成功。未生成新密钥、未改用 HTTPS、未 force push。
- 状态：已解决（2026-11-30）。
