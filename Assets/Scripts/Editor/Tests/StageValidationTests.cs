using System;
using System.Collections.Generic;
using System.Linq;
using ChasingLight.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ChasingLight.Tests
{
    [TestFixture]
    public class StageValidationTests
    {
        private readonly List<StageAsset> _createdAssets = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _createdAssets)
            {
                if (asset != null)
                    UnityEngine.Object.DestroyImmediate(asset);
            }
            _createdAssets.Clear();
        }

        private StageAsset CreateBaseStage(int width = 3, int height = 3, bool includeStart = true, bool includeGoal = true, bool includeEntities = true)
        {
            var stage = ScriptableObject.CreateInstance<StageAsset>();
            stage.Id = Guid.NewGuid().ToString();
            stage.StageNumber = 1;
            stage.Difficulty = Difficulty.Easy;
            stage.Width = width;
            stage.Height = height;
            stage.ShadowSpawnDelaySteps = 3;

            if (includeStart)
                stage.Cells.Add(new CellDefinition(new Vector2Int(0, 0), CellType.Start));
            if (includeGoal)
                stage.Cells.Add(new CellDefinition(new Vector2Int(2, 0), CellType.Goal));
            if (includeEntities)
            {
                stage.Entities.Add(new EntityDefinition(1, EntityType.Player, new Vector2Int(0, 0)));
                stage.Entities.Add(new EntityDefinition(2, EntityType.Shadow, new Vector2Int(0, 0)));
            }

            _createdAssets.Add(stage);
            return stage;
        }

        [Test]
        public void ValidateStage_ValidMinimalStage_ReturnsTrueWithNoErrorsOrWarnings()
        {
            var stage = CreateBaseStage();

            bool ok = stage.ValidateStage(out var errors, out var warnings);

            Assert.IsTrue(ok);
            Assert.That(errors, Is.Empty);
            Assert.That(warnings, Is.Empty);
        }

        [Test]
        public void ValidateStage_InvalidGridDimensions_ReturnsError()
        {
            var badWidth = CreateBaseStage(width: 0, height: 3);
            var badHeight = CreateBaseStage(width: 3, height: -1);

            Assert.IsFalse(badWidth.ValidateStage(out var widthErrors, out _));
            Assert.That(widthErrors, Has.Some.Contains("Invalid grid dimensions"));

            Assert.IsFalse(badHeight.ValidateStage(out var heightErrors, out _));
            Assert.That(heightErrors, Has.Some.Contains("Invalid grid dimensions"));
        }

        [Test]
        public void ValidateStage_MissingOrDuplicateStartAndGoal_ReturnsErrors()
        {
            var missing = CreateBaseStage(includeStart: false, includeGoal: false);
            Assert.IsFalse(missing.ValidateStage(out var missingErrors, out _));
            Assert.That(missingErrors, Has.Some.Contains("Missing Start"));
            Assert.That(missingErrors, Has.Some.Contains("Missing Goal"));

            var duplicates = CreateBaseStage();
            duplicates.Cells.Add(new CellDefinition(new Vector2Int(0, 1), CellType.Start));
            duplicates.Cells.Add(new CellDefinition(new Vector2Int(2, 1), CellType.Goal));
            Assert.IsFalse(duplicates.ValidateStage(out var dupErrors, out _));
            Assert.That(dupErrors, Has.Some.Contains("Start points"));
            Assert.That(dupErrors, Has.Some.Contains("Goal points"));
        }

        [Test]
        public void ValidateStage_GateOrTeleportLinksToMissingSwitch_ReturnsErrors()
        {
            var stage = CreateBaseStage();
            stage.Gates.Add(new GateDefinition(1, new Vector2Int(1, 0), false,
                new SwitchConditionDefinition(LinkLogic.All, new[] { 99 })));
            stage.Teleports.Add(new TeleportDefinition(1, new Vector2Int(1, 1), new Vector2Int(2, 1), true,
                new SwitchConditionDefinition(LinkLogic.All, new[] { 100 })));

            bool ok = stage.ValidateStage(out var errors, out _);

            Assert.IsFalse(ok);
            Assert.That(errors, Has.Some.Contains("Gate #1"));
            Assert.That(errors, Has.Some.Contains("Teleport #1"));
        }

        [Test]
        public void ValidateStage_SwitchLinkedToBothGateAndTeleport_ReturnsError()
        {
            var stage = CreateBaseStage();
            stage.Switches.Add(new SwitchDefinition(1, new Vector2Int(1, 0)));
            stage.Gates.Add(new GateDefinition(1, new Vector2Int(1, 1), false,
                new SwitchConditionDefinition(LinkLogic.All, new[] { 1 })));
            stage.Teleports.Add(new TeleportDefinition(1, new Vector2Int(0, 2), new Vector2Int(2, 2), true,
                new SwitchConditionDefinition(LinkLogic.All, new[] { 1 })));

            bool ok = stage.ValidateStage(out var errors, out _);

            Assert.IsFalse(ok);
            Assert.That(errors, Has.Some.Contains("Switch #1 cannot be linked to both a Bridge and a Teleport"));
        }

        [Test]
        public void AllProductionStageAssets_AreValidAndExportCleanSql()
        {
            var stages = AssetDatabase.FindAssets("t:StageAsset", new[] { "Assets/Data/Levels" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<StageAsset>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(s => s != null)
                .ToList();

            Assert.AreEqual(30, stages.Count, "Dự án phải có đủ 30 StageAsset trong Assets/Data/Levels.");

            foreach (var stage in stages)
            {
                bool valid = stage.ValidateStage(out var errors, out _);
                Assert.IsTrue(valid, $"Stage '{stage.name}' có lỗi ValidateStage: {string.Join("; ", errors)}");
            }

            string sql = StageSeedSqlExporter.BuildSeedSql(stages, out var sqlErrors);
            Assert.That(sqlErrors, Is.Empty);
            Assert.IsNotNull(sql);
        }
    }
}
