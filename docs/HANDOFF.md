# HANDOFF.md — 交接状态快照

> 简明快照，不复制完整汇报。详细技术验证结果见 `docs/TECHNICAL_VALIDATION.md`。

**快照时间**：2026-11-30（P0.3 关键技术验证结束）
**当前任务**：P0.3「关键技术验证（PoC）」— 已完成（物理外设/双屏待人工真机验收）
**下一候选任务**：P0.4「正式架构与迁移契约确认」— 待用户审核确认，本轮不自动开始

## 环境与数据安全

- `Test-DevEnvironment.ps1` 实测：**通过 22 / 失败 0 / 警告 0 / 未验证 0 / 不适用 0**（Git 全局身份已配置 `miozen <halosvon@gmail.com>`）
- 真实旧版备份 `MoneyPOS_备份_1791803272356.zip` 已核实从未被 Git 跟踪，并已安全转移至仓库外 `D:\30_Data\WanxiangPOS-Dev\migration\MoneyPOS_备份_1791803272356.zip`（SHA-256 `ABDEEFBD4AEE46DFE083C8CD8D0A6E5EFC34ED6C5B9E43848FEBE6E44E260399`）
- 旧版参考仓 `D:\20_Projects\wanxiang-pos\money-pos` 保持 `main@af946b899dfb7546b9cf836fd9b4aab0dde02081`，工作区干净，全程严格只读

## 本轮核心产出与验证结果

- 新增独立验证工程目录 `poc/`（与未来正式业务工程隔离）：
  - `PoC1.SqliteEfCore` + `PoC1.SqliteEfCore.Tests`：**20/20 通过**（验证定点整数 `scale=2/3`、`AwayFromZero` 对齐 `HALF_UP`、短生命周期工厂+短事务回滚、并发原子扣减、`ExecuteUpdateAsync`、14 位迁移 ID 升级/失败回滚、WAL 热备）
  - `PoC2.BackupCompat` + `PoC2.BackupCompat.Tests`：**4/4 通过**（含真实旧版备份 37 表 / 39,238 行离线状态机解析，12 张代表性表行数与汇总 100% 一致，单租户 `tenant_id=0` 校验通过，发现外层 `temp_<uuid>/` 包裹目录与 `scale=3` 字段；安全解压拦截 Zip Slip/Bomb）
  - `PoC3.WpfHardware` + `PoC3.WpfHardware.Tests`：**4/4 通过** + `win-x64` 自包含发布（`D:\30_Data\WanxiangPOS-Dev\test\poc3-publish`）冒烟退出码 `0`（枚举 5 个 Windows 打印队列、生成 GBK ESC/POS 与钱箱脉冲、单屏安全降级）
- 文档更新：新增 `docs/TECHNICAL_VALIDATION.md`；更新 `docs/MIGRATION_REVIEW.md`、`docs/DECISIONS.md`（D-012~D-014，含 D-03 保留旧版规则、统一 `WanxiangPOS` 命名、去多租户、四工程纵向切片及“业务架构继承、技术架构原生化”原则）、`docs/CURRENT_PLAN.md`、`docs/HANDOFF.md`

## 待人工验收 / 待确认事项

- 真机人工验收：多显示器物理定位与拔插、实体键盘模拟扫码枪、实体热敏打印队列与钱箱弹开动作（使用 `D:\30_Data\WanxiangPOS-Dev\test\poc3-publish\WanxiangPOS.PoC3.WpfHardware.exe`）
- 仍待人工操作：GitHub 仓库默认分支改回 `main`（D-007）
- 审核确认后方启动 **P0.4 正式架构与迁移契约确认**
