# HANDOFF.md — 交接状态快照

> 简明快照，不复制完整汇报。详细审查结论见 `docs/MIGRATION_REVIEW.md`。

**快照时间**：2026-11-30（第二轮迁移基线审查结束）
**当前任务**：序号 2「旧版系统只读盘点与迁移基线审查」— 已完成
**下一候选任务**：序号 3「技术方案与范围确认」— 待用户确认，本轮不自动开始

## 环境

- Windows 11 IoT 企业版 LTSC（Build 26100）；Windows PowerShell 5.1.26100.9817，另有 pwsh 7.7.0
- .NET SDK 10.0.404（`global.json` 固定），另装 9.0.321；WPF 模板可用；Git 2.56.1（Bash）
- **三个 `WANXIANG_*` 用户级/机器级/进程级环境变量均未设置**；`Test-DevEnvironment.ps1` 在 PowerShell 5.1 下因 UTF-8 编码解析失败，在 pwsh 7 下运行结果为通过 6 / 失败 3 / 警告 1 / 未验证 5，退出码 1
- 检查脚本提示“Git 用户身份未检测到”，与上一轮交接记录冲突；本轮未改 Git 配置
- 新版 remote 实际为 HTTPS（`git config --show-origin` 确认），与 README/D-002 的 SSH 443 记载不一致；`~/.ssh/config` 中主机别名的密钥为 `id_ed25519_github`，README 记为 `id_ed25519`。本轮未改动

## 仓库

- 新版：分支 `dev`，本轮文档变更前的 HEAD 为 `36d5eb3f2f8d36bb2033f37939a4157cb931166f`；本轮提交 SHA 以 `git log -1 --format=%H` 为准
- remote：`https://github.com/miozen/wanxiang-pos.git`（实际值）；规定值仍为 SSH over 443，待用户确认
- 旧版：分支 `main`，HEAD `af946b899dfb7546b9cf836fd9b4aab0dde02081`，工作区干净；本轮严格只读，未修改任何文件
- GitHub 仓库默认分支仍为 `master`，待人工改为 `main`（D-007）

## 本轮产出与关键结论

- 新增 `docs/MIGRATION_REVIEW.md`：功能基线、14 条业务不变量、架构/数据库/备份/界面/测试评估、7~8 阶段迁移建议、风险与待确认事项
- `docs/DECISIONS.md` 追加 D-008：记录本轮源码级只读审查的范围变更（非架构决策）
- 关键结论：旧版 30 个 Flyway 脚本、全库无外键、金额以 `decimal(10,2/12,2)` 为主；备份 ZIP 无格式版本与 hash；CI 不跑 Maven 测试；历史测试记录均未在本次重新验证
- 报告中的 .NET 10/WPF/SQLite 选型与阶段顺序均为**建议**，未写入正式决策

## 已知约束 / 风险

- 环境变量、remote、脚本编码、Git 身份四处不一致待用户确认
- 旧版缺陷（支付找零覆盖、部分退款金额不清零、退款幂等缺租户等）的取舍待用户确认
- 云同步/Telegram 去留、旧备份兼容范围、临时 MariaDB 转换环境可用性待确认
- SQLite 并发与精度、Windows 真机设备、数据对账均需专项验证

## 继续开发前

按 `AGENTS.md` 顺序读取 `CURRENT_PLAN.md` → `HANDOFF.md` → `DECISIONS.md`，并阅读 `MIGRATION_REVIEW.md`。**不自动进入序号 3**。
