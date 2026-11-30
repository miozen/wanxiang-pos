# HANDOFF.md — 交接状态快照

> 简明快照，不复制完整汇报。正式架构见 `docs/ARCHITECTURE.md`，正式迁移契约见 `docs/MIGRATION_CONTRACT.md`。

**快照时间**：2026-11-30（P0.4 正式架构与迁移契约确认结束）
**当前任务**：P0.4「正式架构与迁移契约确认」— 已完成
**下一候选任务**：P1「基础工程建设」— 待用户审核确认后授权开始，本轮不自动创建正式业务工程

## 环境与仓库状态

- `Test-DevEnvironment.ps1`：22 通过 / 0 失败 / 0 警告；分支模型已对齐：**GitHub 默认分支已实测指向 `refs/heads/main`**（D-007 完结），日常开发在 `dev`
- 旧版参考仓 `D:\20_Projects\wanxiang-pos\money-pos`：`main@af946b899dfb7546b9cf836fd9b4aab0dde02081`，工作区干净，全程严格只读
- 真实旧版备份 `MoneyPOS_备份_1791803272356.zip` 仅存于 `D:\30_Data\WanxiangPOS-Dev\migration\`（仓库外，未进 Git）

## 本轮核心产出与关键事实

- 新增正式文档：[ARCHITECTURE.md](file:///D:/20_Projects/wanxiang-pos/wanxiang-pos/docs/ARCHITECTURE.md) 与 [MIGRATION_CONTRACT.md](file:///D:/20_Projects/wanxiang-pos/wanxiang-pos/docs/MIGRATION_CONTRACT.md)
- 同步更新：[CURRENT_PLAN.md](file:///D:/20_Projects/wanxiang-pos/wanxiang-pos/docs/CURRENT_PLAN.md)（纵向切片 P1~P7 路线与 P1 具体验收标准）、[DECISIONS.md](file:///D:/20_Projects/wanxiang-pos/wanxiang-pos/docs/DECISIONS.md)（D-007 完结、新增 D-015）、[TECHNICAL_VALIDATION.md](file:///D:/20_Projects/wanxiang-pos/wanxiang-pos/docs/TECHNICAL_VALIDATION.md)（同步 P0.4 选型与隔离结论）
- 定向核查结论：
  - 真实备份 `Ver=2.2.0`（2026-10-12，统一版本号契约 `7726b87` 前）的 `flyway_schema_history` 仅执行到 `V1.0.3`（43 张建表 = 37 张有数据表 + 6 张历史空表）；
  - 参考源码 `main@af946b8`（`v1.0.14`，2026-10-26）共 30 个 Flyway 脚本（`V1.0.0~V1.0.29`，66 张表，多出的 23 张为权益、日序列、用户名保留、会员合并与云同步表）；
  - 新版兼容导入器契约锁定为同时支持 `V1.0.3` 与 `V1.0.29` 跨度，现场终态版本于 P6/P7 正式导出时确认

## 待办 / 审核门禁

- **当前暂停**：等待用户审阅 `ARCHITECTURE.md`、`MIGRATION_CONTRACT.md` 与 `CURRENT_PLAN.md`，授权启动 **P1 基础工程建设**
- 实体双屏、扫码枪、打印机及钱箱真机验收已延后至对应业务开发阶段（上线前必完）
