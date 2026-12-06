using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ChasingLight.Tests
{
    [TestFixture]
    public class StageSimulationTests
    {
        [Test]
        public void Coop_GhostStepsOnSwitch_PlayerStepsOnGate_PlayerStands()
        {
            // Grid 5x5:
            // y=1: (1,1) Floor, (2,1) Gate 1 (initially closed, controlled by Switch 1)
            // y=2: (1,2) Floor, (2,2) Switch 1 (Hold mode)
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(1, 1), CellType.Floor),
                new CellData(new Vector2Int(2, 1), CellType.Gate),
                new CellData(new Vector2Int(1, 2), CellType.Floor),
                new CellData(new Vector2Int(2, 2), CellType.Switch),
            };

            var grid = new GridData(5, 5, cells);

            var entities = new List<EntityData>
            {
                new EntityData(1, EntityType.Player, new Vector2Int(1, 1)),
                new EntityData(2, EntityType.Shadow, new Vector2Int(1, 2))
            };

            var switches = new List<SwitchData>
            {
                new SwitchData(1, new Vector2Int(2, 2), SwitchMode.Hold, initialActivated: false)
            };

            var gates = new List<GateData>
            {
                new GateData(1, new Vector2Int(2, 1), new SwitchCondition(LinkLogic.All, new List<int> { 1 }), initialSolid: false)
            };

            var stageData = new StageData(
                id: "test-coop",
                stageNumber: 1,
                difficulty: Difficulty.Easy,
                grid: grid,
                entities: entities,
                shadowSpawnDelaySteps: 1,
                switches: switches,
                gates: gates,
                teleports: new List<TeleportData>(),
                stateStars: new List<StateStar>()
            );

            var state = new StageState(stageData);
            state.Entities[2].Active = true;
            state.History.Add(EntityCommand.Right); // Shadow will execute this command
            state.StepCount = 1;

            var simulation = new StageSimulation(state);

            // Execute: Player moves Right to Gate (2,1), Shadow moves Right to Switch (2,2)
            var result = simulation.ExecuteStep(EntityCommand.Right);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(new Vector2Int(2, 1), state.Entities[1].Position, "Player phải ở vị trí Gate (2,1)");
            Assert.AreEqual(new Vector2Int(2, 2), state.Entities[2].Position, "Ghost phải ở vị trí Switch (2,2)");
            Assert.IsTrue(state.SwitchStates[1], "Switch 1 phải bật khi Ghost dẫm lên");
            Assert.IsTrue(state.GateStates[1], "Gate 1 phải mở thành sàn vững");
            Assert.IsTrue(state.Entities[1].Alive, "Player phải đứng vững, KHÔNG được rơi chết!");
            Assert.AreEqual(0, result.Falls.Count, "Không có thực thể nào bị rơi trong lượt phối hợp này");
        }

        [Test]
        public void FallOntoSwitch_ActivatesGateInNextIteration()
        {
            // Player tại (1, 3). Ô (2, 3) trống.
            // Dưới (2, 3) là (2, 1) có Switch 1 (Hold mode).
            // Switch 1 mở Gate 1 tại (4, 1).
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(1, 3), CellType.Floor),
                new CellData(new Vector2Int(2, 1), CellType.Switch),
                new CellData(new Vector2Int(4, 1), CellType.Gate),
            };

            var grid = new GridData(5, 5, cells);

            var entities = new List<EntityData>
            {
                new EntityData(1, EntityType.Player, new Vector2Int(1, 3))
            };

            var switches = new List<SwitchData>
            {
                new SwitchData(1, new Vector2Int(2, 1), SwitchMode.Hold, initialActivated: false)
            };

            var gates = new List<GateData>
            {
                new GateData(1, new Vector2Int(4, 1), new SwitchCondition(LinkLogic.All, new List<int> { 1 }), initialSolid: false)
            };

            var stageData = new StageData(
                id: "test-fall-switch",
                stageNumber: 1,
                difficulty: Difficulty.Easy,
                grid: grid,
                entities: entities,
                shadowSpawnDelaySteps: 5,
                switches: switches,
                gates: gates,
                teleports: new List<TeleportData>(),
                stateStars: new List<StateStar>()
            );

            var state = new StageState(stageData);
            var simulation = new StageSimulation(state);

            // Player bước sang phải vào khoảng không (2, 3) -> Rơi tự do xuống (2, 1)
            var result = simulation.ExecuteStep(EntityCommand.Right);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(new Vector2Int(2, 1), state.Entities[1].Position, "Player phải tiếp đất tại vị trí Switch (2,1)");
            Assert.IsTrue(state.Entities[1].Alive, "Player còn sống khi tiếp đất an toàn trên sàn Switch");
            Assert.IsTrue(state.SwitchStates[1], "Switch 1 phải được kích hoạt sau khi rơi chạm vào");
            Assert.IsTrue(state.GateStates[1], "Gate 1 phải được mở ra ở iteration kế tiếp");
            Assert.AreEqual(1, result.Falls.Count, "Ghi nhận 1 sự kiện rơi");
        }

        [Test]
        public void SimultaneousTeleport_BothEntitiesSwapPositions()
        {
            // Cổng Teleport 1 kết nối A (2, 1) và B (4, 1).
            // Player tại (1, 1) bước Right sang A (2, 1).
            // Ghost tại (5, 1) bước Left sang B (4, 1).
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(1, 1), CellType.Floor),
                new CellData(new Vector2Int(2, 1), CellType.Teleport),
                new CellData(new Vector2Int(4, 1), CellType.Teleport),
                new CellData(new Vector2Int(5, 1), CellType.Floor),
            };

            var grid = new GridData(3, 7, cells);

            var entities = new List<EntityData>
            {
                new EntityData(1, EntityType.Player, new Vector2Int(1, 1)),
                new EntityData(2, EntityType.Shadow, new Vector2Int(5, 1))
            };

            var teleports = new List<TeleportData>
            {
                new TeleportData(1, new Vector2Int(2, 1), new Vector2Int(4, 1), condition: null, initialEnabled: true)
            };

            var stageData = new StageData(
                id: "test-teleport-swap",
                stageNumber: 1,
                difficulty: Difficulty.Easy,
                grid: grid,
                entities: entities,
                shadowSpawnDelaySteps: 1,
                switches: new List<SwitchData>(),
                gates: new List<GateData>(),
                teleports: teleports,
                stateStars: new List<StateStar>()
            );

            var state = new StageState(stageData);
            state.Entities[2].Active = true;
            state.History.Add(EntityCommand.Left); // Shadow will execute Left this turn
            state.StepCount = 1;

            var simulation = new StageSimulation(state);

            // Player moves Right to (2, 1), Ghost moves Left to (4, 1)
            var result = simulation.ExecuteStep(EntityCommand.Right);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(new Vector2Int(4, 1), state.Entities[1].Position, "Player phải dịch chuyển từ A sang B (4,1)");
            Assert.AreEqual(new Vector2Int(2, 1), state.Entities[2].Position, "Ghost phải dịch chuyển từ B sang A (2,1)");
            Assert.IsFalse(state.TeleportStates[1], "Cổng 1 phải đóng sau khi cả hai đã sử dụng");
            Assert.AreEqual(2, result.Teleports.Count, "Cả hai thực thể đều phải có sự kiện Teleport");
        }

        [Test]
        public void StepOffHoldSwitch_GateClosesAndPlayerFalls()
        {
            // Player tại (1, 1) (Switch 1 Hold). Gate 1 tại (2, 1) ban đầu đóng.
            // Dưới (2, 1) là ô trống (vực).
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(1, 1), CellType.Switch),
                new CellData(new Vector2Int(2, 1), CellType.Gate),
            };

            var grid = new GridData(3, 4, cells);

            var entities = new List<EntityData>
            {
                new EntityData(1, EntityType.Player, new Vector2Int(1, 1))
            };

            var switches = new List<SwitchData>
            {
                new SwitchData(1, new Vector2Int(1, 1), SwitchMode.Hold, initialActivated: true)
            };

            var gates = new List<GateData>
            {
                new GateData(1, new Vector2Int(2, 1), new SwitchCondition(LinkLogic.All, new List<int> { 1 }), initialSolid: false)
            };

            var stageData = new StageData(
                id: "test-stepoff",
                stageNumber: 1,
                difficulty: Difficulty.Easy,
                grid: grid,
                entities: entities,
                shadowSpawnDelaySteps: 5,
                switches: switches,
                gates: gates,
                teleports: new List<TeleportData>(),
                stateStars: new List<StateStar>()
            );

            var state = new StageState(stageData);
            // Player đang đứng đè switch
            state.SwitchStates[1] = true;
            state.GateStates[1] = true;

            var simulation = new StageSimulation(state);

            // Player bước sang phải vào Gate (2, 1). Vì rời switch nên cổng sập và rơi!
            var result = simulation.ExecuteStep(EntityCommand.Right);

            Assert.IsTrue(result.Success);
            Assert.IsFalse(state.SwitchStates[1], "Switch 1 phải tắt vì Player rời đi");
            Assert.IsFalse(state.GateStates[1], "Gate 1 phải đóng lại");
            Assert.IsFalse(state.Entities[1].Alive, "Player phải rơi xuống vực và chết");
            Assert.AreEqual(StageStatus.Lost, state.Status, "Trạng thái game chuyển sang Lost");
        }
        [Test]
        public void SimultaneousFall_BothInAir_ShadowActivatesSwitch_PlayerLandsOnGate_PlayerSurvives()
        {
            // Tái hiện chính xác bug kịch bản trong ảnh NewStage:
            // Nhánh trái: Shadow tại (2, 3), bước Right ra không trung (3, 3), dưới là Switch 3 tại (3, 2).
            // Nhánh phải: Player tại (7, 2), bước Left ra không trung (6, 2), dưới là Gate 1 tại (6, 1).
            // Cả 2 cùng lơ lửng trên không và cần trọng lực kéo xuống 1 ô.
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(2, 3), CellType.Floor),
                new CellData(new Vector2Int(3, 2), CellType.Switch),
                new CellData(new Vector2Int(7, 2), CellType.Floor),
                new CellData(new Vector2Int(6, 1), CellType.Gate),
            };

            var grid = new GridData(8, 11, cells);

            var entities = new List<EntityData>
            {
                new EntityData(1, EntityType.Player, new Vector2Int(7, 2)),
                new EntityData(2, EntityType.Shadow, new Vector2Int(2, 3))
            };

            var switches = new List<SwitchData>
            {
                new SwitchData(3, new Vector2Int(3, 2), SwitchMode.Hold, initialActivated: false)
            };

            var gates = new List<GateData>
            {
                new GateData(1, new Vector2Int(6, 1),
                    new SwitchCondition(LinkLogic.All, new List<int> { 3 }),
                    initialSolid: false)
            };

            var stageData = new StageData(
                id: "test-simultaneous-fall",
                stageNumber: 1,
                difficulty: Difficulty.Easy,
                grid: grid,
                entities: entities,
                shadowSpawnDelaySteps: 1,
                switches: switches,
                gates: gates,
                teleports: new List<TeleportData>(),
                stateStars: new List<StateStar>()
            );

            var state = new StageState(stageData);
            state.Entities[2].Active = true;
            state.History.Add(EntityCommand.Right); // Shadow will execute Right
            state.StepCount = 1;

            var simulation = new StageSimulation(state);

            // Execute: Player moves Left, Shadow moves Right
            var result = simulation.ExecuteStep(EntityCommand.Left);

            Assert.IsTrue(result.Success);
            Assert.IsTrue(state.SwitchStates[3], "Switch 3 phải ON khi Shadow rơi chạm đất");
            Assert.IsTrue(state.GateStates[1], "Gate 1 phải mở để đón chân Player");
            Assert.IsTrue(state.Entities[1].Alive, "Player KHÔNG được chết — Gate 1 phải đỡ được Player!");
            Assert.AreEqual(new Vector2Int(6, 1), state.Entities[1].Position, "Player tiếp đất an toàn tại Gate 1 (6, 1)");
            Assert.AreEqual(new Vector2Int(3, 2), state.Entities[2].Position, "Shadow tiếp đất an toàn tại Switch 3 (3, 2)");
            Assert.AreEqual(StageStatus.Playing, state.Status);
        }

        [Test]
        public void CliffFall_WalksIntoEndlessAbyss_DiesPromptlyWithoutInfiniteLoop()
        {
            // Player tại (1, 1). Bấm Right sang (2, 1) là khoảng không vô tận.
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(1, 1), CellType.Floor),
            };

            var grid = new GridData(5, 5, cells);
            var entities = new List<EntityData>
            {
                new EntityData(1, EntityType.Player, new Vector2Int(1, 1))
            };

            var stageData = new StageData("test-cliff", 1, Difficulty.Easy, grid, entities, 5,
                new List<SwitchData>(), new List<GateData>(), new List<TeleportData>(), new List<StateStar>());
            var state = new StageState(stageData);

            var simulation = new StageSimulation(state);
            var result = simulation.ExecuteStep(EntityCommand.Right);

            Assert.IsTrue(result.Success);
            Assert.IsFalse(state.Entities[1].Alive, "Player phải chết vì rơi xuống vực không có sàn");
            Assert.AreEqual(new Vector2Int(2, -1), state.Entities[1].Position, "Tọa độ Player ở ngoài biên y=-1");
            Assert.AreEqual(StageStatus.Lost, state.Status);
        }

        [Test]
        public void ReachGoal_WinsAndCalculatesOneToThreeStarsByTime()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 0), CellType.Floor),
                new CellData(new Vector2Int(1, 0), CellType.Goal),
            };
            var grid = new GridData(2, 3, cells);
            var stateStars = new List<StateStar>
            {
                new StateStar(false, 0),
                new StateStar(true, 420),
                new StateStar(true, 180)
            };

            StepResult RunToGoal(int elapsedSeconds)
            {
                var entities = new List<EntityData> { new EntityData(1, EntityType.Player, new Vector2Int(0, 0)) };
                var data = new StageData("test-goal-stars", 1, Difficulty.Easy, grid, entities, 5,
                    new List<SwitchData>(), new List<GateData>(), new List<TeleportData>(), stateStars);
                var state = new StageState(data);
                var sim = new StageSimulation(state);
                sim.TickTime(elapsedSeconds);
                return sim.ExecuteStep(EntityCommand.Right);
            }

            var threeStars = RunToGoal(120);
            Assert.IsTrue(threeStars.Success);
            Assert.AreEqual(StageStatus.Won, threeStars.Status);
            Assert.AreEqual(3, threeStars.StarsEarned);

            var twoStars = RunToGoal(300);
            Assert.AreEqual(StageStatus.Won, twoStars.Status);
            Assert.AreEqual(2, twoStars.StarsEarned);

            var oneStar = RunToGoal(500);
            Assert.AreEqual(StageStatus.Won, oneStar.Status);
            Assert.AreEqual(1, oneStar.StarsEarned);
        }

        [Test]
        public void Shadow_SpawnsAtDelayStep_AndBecomesIdleAfterHistoryEnds()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 1), CellType.Start),
                new CellData(new Vector2Int(1, 1), CellType.Floor),
                new CellData(new Vector2Int(2, 1), CellType.Floor),
                new CellData(new Vector2Int(3, 1), CellType.Floor),
                new CellData(new Vector2Int(4, 1), CellType.Floor),
                new CellData(new Vector2Int(5, 1), CellType.Floor),
            };
            var grid = new GridData(3, 6, cells);
            var entities = new List<EntityData>
            {
                new EntityData(1, EntityType.Player, new Vector2Int(0, 1)),
                new EntityData(2, EntityType.Shadow, new Vector2Int(0, 1))
            };
            var data = new StageData("test-shadow-delay", 1, Difficulty.Easy, grid, entities,
                shadowSpawnDelaySteps: 2, new List<SwitchData>(), new List<GateData>(),
                new List<TeleportData>(), new List<StateStar>());
            var state = new StageState(data);
            var sim = new StageSimulation(state);

            // Bước 1: chưa đủ delay -> Shadow chưa spawn
            var step1 = sim.ExecuteStep(EntityCommand.Right);
            Assert.IsFalse(state.Entities[2].Active);
            Assert.AreEqual(0, step1.Spawns.Count);

            // Bước 2: đạt delay=2 -> Shadow spawn tại Start (0, 1) nhưng chưa di chuyển
            var step2 = sim.ExecuteStep(EntityCommand.Right);
            Assert.IsTrue(state.Entities[2].Active);
            Assert.AreEqual(1, step2.Spawns.Count);
            Assert.AreEqual(new Vector2Int(0, 1), state.Entities[2].Position);

            // Bước 3 & 4: Shadow lặp lại 2 lệnh đầu (Right, Right)
            var step3 = sim.ExecuteStep(EntityCommand.Right);
            Assert.AreEqual(EntityCommand.Right, step3.ShadowCommand);
            Assert.AreEqual(new Vector2Int(1, 1), state.Entities[2].Position);

            var step4 = sim.ExecuteStep(EntityCommand.Right);
            Assert.AreEqual(EntityCommand.Right, step4.ShadowCommand);
            Assert.AreEqual(new Vector2Int(2, 1), state.Entities[2].Position);

            // Bước 5: hết N bước lịch sử -> Shadow đứng yên (None)
            var step5 = sim.ExecuteStep(EntityCommand.Right);
            Assert.AreEqual(EntityCommand.None, step5.ShadowCommand);
            Assert.AreEqual(new Vector2Int(2, 1), state.Entities[2].Position);
        }

        [Test]
        public void Collision_PlayerAndShadowMeetOnSameTile_LosesGame()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 0), CellType.Floor),
                new CellData(new Vector2Int(1, 0), CellType.Floor),
                new CellData(new Vector2Int(2, 0), CellType.Floor),
            };
            var grid = new GridData(2, 3, cells);
            var entities = new List<EntityData>
            {
                new EntityData(1, EntityType.Player, new Vector2Int(0, 0)),
                new EntityData(2, EntityType.Shadow, new Vector2Int(2, 0)),
            };
            var data = new StageData("test-same-tile", 1, Difficulty.Easy, grid, entities,
                shadowSpawnDelaySteps: 1, new List<SwitchData>(), new List<GateData>(),
                new List<TeleportData>(), new List<StateStar>());
            var state = new StageState(data);
            state.Entities[2].Active = true;
            state.History.Add(EntityCommand.Left);
            state.StepCount = 1;

            var sim = new StageSimulation(state);
            var result = sim.ExecuteStep(EntityCommand.Right);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(new Vector2Int(1, 0), state.Entities[1].Position);
            Assert.AreEqual(new Vector2Int(1, 0), state.Entities[2].Position);
            Assert.AreEqual(StageStatus.Lost, result.Status);
            Assert.AreEqual(0, result.StarsEarned);
        }

        [Test]
        public void Collision_PlayerAndShadowSwapAdjacentTiles_LosesGame()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 0), CellType.Floor),
                new CellData(new Vector2Int(1, 0), CellType.Floor),
            };
            var grid = new GridData(2, 2, cells);
            var entities = new List<EntityData>
            {
                new EntityData(1, EntityType.Player, new Vector2Int(0, 0)),
                new EntityData(2, EntityType.Shadow, new Vector2Int(1, 0)),
            };
            var data = new StageData("test-swap-collision", 1, Difficulty.Easy, grid, entities,
                shadowSpawnDelaySteps: 1, new List<SwitchData>(), new List<GateData>(),
                new List<TeleportData>(), new List<StateStar>());
            var state = new StageState(data);
            state.Entities[2].Active = true;
            state.History.Add(EntityCommand.Left);
            state.StepCount = 1;

            var sim = new StageSimulation(state);
            var result = sim.ExecuteStep(EntityCommand.Right);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(StageStatus.Lost, result.Status);
            Assert.AreEqual(0, result.StarsEarned);
        }

        [Test]
        public void Collision_PlayerReachesGoalWhileCaughtByShadow_LosesInsteadOfWinning()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 0), CellType.Floor),
                new CellData(new Vector2Int(1, 0), CellType.Goal),
                new CellData(new Vector2Int(2, 0), CellType.Floor),
            };
            var grid = new GridData(2, 3, cells);
            var entities = new List<EntityData>
            {
                new EntityData(1, EntityType.Player, new Vector2Int(0, 0)),
                new EntityData(2, EntityType.Shadow, new Vector2Int(2, 0)),
            };
            var data = new StageData("test-goal-caught", 1, Difficulty.Easy, grid, entities,
                shadowSpawnDelaySteps: 1, new List<SwitchData>(), new List<GateData>(),
                new List<TeleportData>(), new List<StateStar>());
            var state = new StageState(data);
            state.Entities[2].Active = true;
            state.History.Add(EntityCommand.Left);
            state.StepCount = 1;

            var sim = new StageSimulation(state);
            var result = sim.ExecuteStep(EntityCommand.Right);

            Assert.AreEqual(StageStatus.Lost, result.Status);
            Assert.AreEqual(0, result.StarsEarned);
        }

        [Test]
        public void TeleportLoop_FiveTeleportsInSingleTurn_EliminatesPlayerAndLoses()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 0), CellType.Floor),
                new CellData(new Vector2Int(1, 0), CellType.Teleport),
                new CellData(new Vector2Int(3, 0), CellType.Teleport),
                new CellData(new Vector2Int(1, 1), CellType.Switch),
            };
            var grid = new GridData(3, 5, cells);
            var entities = new List<EntityData>
            {
                new EntityData(1, EntityType.Player, new Vector2Int(0, 0)),
                new EntityData(2, EntityType.Shadow, new Vector2Int(1, 1)),
            };
            var switches = new List<SwitchData>
            {
                new SwitchData(1, new Vector2Int(1, 1), SwitchMode.Hold, initialActivated: false)
            };
            var teleports = new List<TeleportData>
            {
                new TeleportData(1, new Vector2Int(1, 0), new Vector2Int(3, 0),
                    new SwitchCondition(LinkLogic.All, new List<int> { 1 }), initialEnabled: false)
            };
            var data = new StageData("test-tp-loop", 1, Difficulty.Hard, grid, entities,
                shadowSpawnDelaySteps: 1, switches, new List<GateData>(), teleports, new List<StateStar>());
            var state = new StageState(data);
            state.Entities[2].Active = true;
            state.History.Add(EntityCommand.None);
            state.StepCount = 1;

            var sim = new StageSimulation(state);
            var result = sim.ExecuteStep(EntityCommand.Right);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(5, result.Teleports.Count);
            Assert.IsFalse(state.Entities[1].Alive);
            Assert.AreEqual(StageStatus.Lost, result.Status);
        }

        [Test]
        public void Teleport_WithSwitchCondition_TurnsOffTeleportAndLinkedSwitchesAfterUse()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 0), CellType.Floor),
                new CellData(new Vector2Int(1, 0), CellType.Teleport),
                new CellData(new Vector2Int(3, 0), CellType.Teleport),
                new CellData(new Vector2Int(1, 1), CellType.Switch),
            };
            var grid = new GridData(3, 5, cells);
            var entities = new List<EntityData> { new EntityData(1, EntityType.Player, new Vector2Int(0, 0)) };
            var switches = new List<SwitchData>
            {
                new SwitchData(1, new Vector2Int(1, 1), SwitchMode.Latching, initialActivated: true)
            };
            var teleports = new List<TeleportData>
            {
                new TeleportData(1, new Vector2Int(1, 0), new Vector2Int(3, 0),
                    new SwitchCondition(LinkLogic.All, new List<int> { 1 }), initialEnabled: true)
            };
            var data = new StageData("test-tp-disable", 1, Difficulty.Normal, grid, entities,
                shadowSpawnDelaySteps: 5, switches, new List<GateData>(), teleports, new List<StateStar>());
            var state = new StageState(data);

            var sim = new StageSimulation(state);
            var result = sim.ExecuteStep(EntityCommand.Right);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(new Vector2Int(3, 0), state.Entities[1].Position);
            Assert.IsFalse(state.TeleportStates[1]);
            Assert.IsFalse(state.SwitchStates[1]);
        }

        [Test]
        public void Gate_InitialSolidTrue_ClosesWhenLinkedSwitchActivated()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 1), CellType.Floor),
                new CellData(new Vector2Int(1, 1), CellType.Switch),
                new CellData(new Vector2Int(3, 1), CellType.Gate),
            };
            var grid = new GridData(3, 5, cells);
            var entities = new List<EntityData> { new EntityData(1, EntityType.Player, new Vector2Int(0, 1)) };
            var switches = new List<SwitchData>
            {
                new SwitchData(1, new Vector2Int(1, 1), SwitchMode.Latching, initialActivated: false)
            };
            var gates = new List<GateData>
            {
                new GateData(1, new Vector2Int(3, 1),
                    new SwitchCondition(LinkLogic.All, new List<int> { 1 }), initialSolid: true)
            };
            var data = new StageData("test-gate-inverse", 1, Difficulty.Normal, grid, entities,
                shadowSpawnDelaySteps: 5, switches, gates, new List<TeleportData>(), new List<StateStar>());
            var state = new StageState(data);
            Assert.IsTrue(state.GateStates[1]);

            var sim = new StageSimulation(state);
            sim.ExecuteStep(EntityCommand.Right);

            Assert.IsTrue(state.SwitchStates[1]);
            Assert.IsFalse(state.GateStates[1]);
        }

        [Test]
        public void SwitchMode_Latching_RemainsActivatedAfterPlayerStepsOff()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 0), CellType.Switch),
                new CellData(new Vector2Int(1, 0), CellType.Floor),
                new CellData(new Vector2Int(2, 0), CellType.Gate),
            };
            var grid = new GridData(2, 4, cells);
            var entities = new List<EntityData> { new EntityData(1, EntityType.Player, new Vector2Int(0, 0)) };
            var switches = new List<SwitchData>
            {
                new SwitchData(1, new Vector2Int(0, 0), SwitchMode.Latching, initialActivated: true)
            };
            var gates = new List<GateData>
            {
                new GateData(1, new Vector2Int(2, 0),
                    new SwitchCondition(LinkLogic.All, new List<int> { 1 }), initialSolid: false)
            };
            var data = new StageData("test-latching", 1, Difficulty.Easy, grid, entities,
                shadowSpawnDelaySteps: 5, switches, gates, new List<TeleportData>(), new List<StateStar>());
            var state = new StageState(data);
            state.GateStates[1] = true;

            var sim = new StageSimulation(state);
            sim.ExecuteStep(EntityCommand.Right);

            Assert.AreEqual(new Vector2Int(1, 0), state.Entities[1].Position);
            Assert.IsTrue(state.SwitchStates[1]);
            Assert.IsTrue(state.GateStates[1]);
        }

        [Test]
        public void LinkLogic_Any_OpensGateWhenOnlyOneSwitchIsActive()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 0), CellType.Floor),
                new CellData(new Vector2Int(1, 0), CellType.Switch),
                new CellData(new Vector2Int(2, 0), CellType.Switch),
                new CellData(new Vector2Int(3, 0), CellType.Gate),
            };
            var grid = new GridData(2, 4, cells);
            var entities = new List<EntityData> { new EntityData(1, EntityType.Player, new Vector2Int(0, 0)) };
            var switches = new List<SwitchData>
            {
                new SwitchData(1, new Vector2Int(1, 0), SwitchMode.Latching, initialActivated: false),
                new SwitchData(2, new Vector2Int(2, 0), SwitchMode.Latching, initialActivated: false),
            };
            var gates = new List<GateData>
            {
                new GateData(1, new Vector2Int(3, 0),
                    new SwitchCondition(LinkLogic.Any, new List<int> { 1, 2 }), initialSolid: false)
            };
            var data = new StageData("test-any-logic", 1, Difficulty.Normal, grid, entities,
                shadowSpawnDelaySteps: 5, switches, gates, new List<TeleportData>(), new List<StateStar>());
            var state = new StageState(data);

            var sim = new StageSimulation(state);
            sim.ExecuteStep(EntityCommand.Right);

            Assert.IsTrue(state.SwitchStates[1]);
            Assert.IsFalse(state.SwitchStates[2]);
            Assert.IsTrue(state.GateStates[1]);
        }

        [Test]
        public void PoleAndPoleTile_PlayerStandsOnPoleTileButFallsThroughPole()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 2), CellType.PoleTile),
                new CellData(new Vector2Int(1, 2), CellType.Pole),
                new CellData(new Vector2Int(1, 0), CellType.Floor),
            };
            var grid = new GridData(4, 3, cells);
            var entities = new List<EntityData> { new EntityData(1, EntityType.Player, new Vector2Int(0, 2)) };
            var data = new StageData("test-pole", 1, Difficulty.Easy, grid, entities,
                shadowSpawnDelaySteps: 5, new List<SwitchData>(), new List<GateData>(),
                new List<TeleportData>(), new List<StateStar>());
            var state = new StageState(data);

            var rules = new GameRules();
            Assert.IsTrue(rules.CanStandAt(state, new Vector2Int(0, 2)));
            Assert.IsFalse(rules.CanStandAt(state, new Vector2Int(1, 2)));

            var sim = new StageSimulation(state);
            var result = sim.ExecuteStep(EntityCommand.Right);

            Assert.AreEqual(new Vector2Int(1, 0), state.Entities[1].Position);
            Assert.AreEqual(1, result.Falls.Count);
        }

        [Test]
        public void InvalidMove_OutOfGridBounds_DisallowedByCanExecuteStep()
        {
            var cells = new List<CellData> { new CellData(new Vector2Int(0, 0), CellType.Floor) };
            var grid = new GridData(2, 2, cells);
            var entities = new List<EntityData> { new EntityData(1, EntityType.Player, new Vector2Int(0, 0)) };
            var data = new StageData("test-oob", 1, Difficulty.Easy, grid, entities,
                shadowSpawnDelaySteps: 5, new List<SwitchData>(), new List<GateData>(),
                new List<TeleportData>(), new List<StateStar>());
            var state = new StageState(data);
            var sim = new StageSimulation(state);

            Assert.IsFalse(sim.CanExecuteStep(EntityCommand.Left));
            Assert.IsFalse(sim.CanExecuteStep(EntityCommand.None));
        }

        [Test]
        public void EndedStage_TickTimeAndExecuteStepDoNotModifyState()
        {
            var cells = new List<CellData>
            {
                new CellData(new Vector2Int(0, 0), CellType.Floor),
                new CellData(new Vector2Int(1, 0), CellType.Goal),
            };
            var grid = new GridData(2, 3, cells);
            var entities = new List<EntityData> { new EntityData(1, EntityType.Player, new Vector2Int(0, 0)) };
            var data = new StageData("test-ended", 1, Difficulty.Easy, grid, entities,
                shadowSpawnDelaySteps: 5, new List<SwitchData>(), new List<GateData>(),
                new List<TeleportData>(), new List<StateStar>());
            var state = new StageState(data);
            var sim = new StageSimulation(state);

            sim.TickTime(45);
            var winResult = sim.ExecuteStep(EntityCommand.Right);
            Assert.AreEqual(StageStatus.Won, winResult.Status);

            sim.TickTime(30);
            Assert.AreEqual(45, state.ElapsedTimeSeconds);

            var extraStep = sim.ExecuteStep(EntityCommand.Left);
            Assert.IsFalse(extraStep.Success);
            Assert.AreEqual(1, state.StepCount);
        }
    }
}
