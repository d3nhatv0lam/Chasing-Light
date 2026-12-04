using System;
using System.Collections.Generic;
using ChasingLight.Editor;
using NUnit.Framework;
using UnityEngine;

namespace ChasingLight.Tests
{
    [TestFixture]
    public class StageSeedSqlExporterTests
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

        private StageAsset CreateStage(string id, int stageNumber, Difficulty difficulty)
        {
            var asset = ScriptableObject.CreateInstance<StageAsset>();
            asset.name = $"{difficulty}Stage_{stageNumber:00}";
            asset.Id = id;
            asset.StageNumber = stageNumber;
            asset.Difficulty = difficulty;
            _createdAssets.Add(asset);
            return asset;
        }

        [Test]
        public void BuildSeedSql_SortsByDifficultyThenStageNumberAndFormatsCorrectly()
        {
            var hard2 = CreateStage("1a744de8-14cb-4df6-a730-2c8c47458450", 2, Difficulty.Hard);
            var easy1 = CreateStage("6f2174b4-18aa-4071-b115-1df3f3a0cb1c", 1, Difficulty.Easy);
            var normal1 = CreateStage("91078185-3d1d-442c-a35b-593e0ffcc8a3", 1, Difficulty.Normal);

            string sql = StageSeedSqlExporter.BuildSeedSql(new[] { hard2, easy1, normal1 }, out var errors);

            Assert.That(errors, Is.Empty);
            Assert.That(sql, Is.Not.Null);

            string expected =
                "-- ============================================================\n" +
                "-- Sync 3 Stages to Supabase (table: stages)\n" +
                "-- Difficulty: 0 = Easy, 1 = Normal/Medium, 2 = Hard\n" +
                "-- ============================================================\n" +
                "INSERT INTO public.stages (id, stage_number, difficulty, created_at)\n" +
                "VALUES\n" +
                "  ('6f2174b4-18aa-4071-b115-1df3f3a0cb1c', 1, 0, now()), -- Easy Stage 1\n" +
                "  ('91078185-3d1d-442c-a35b-593e0ffcc8a3', 1, 1, now()), -- Normal Stage 1\n" +
                "  ('1a744de8-14cb-4df6-a730-2c8c47458450', 2, 2, now()) -- Hard Stage 2\n" +
                "ON CONFLICT (id) DO UPDATE SET\n" +
                "  stage_number = EXCLUDED.stage_number,\n" +
                "  difficulty = EXCLUDED.difficulty;\n";

            Assert.That(sql, Is.EqualTo(expected));
        }

        [Test]
        public void BuildSeedSql_FailsWhenGuidInvalidOrEmpty()
        {
            var invalid = CreateStage("not-a-guid", 1, Difficulty.Easy);
            var empty = CreateStage(Guid.Empty.ToString(), 2, Difficulty.Easy);

            string sql = StageSeedSqlExporter.BuildSeedSql(new[] { invalid, empty }, out var errors);

            Assert.That(sql, Is.Null);
            Assert.That(errors.Count, Is.EqualTo(2));
        }

        [Test]
        public void BuildSeedSql_FailsWhenDuplicateId()
        {
            const string sharedId = "6f2174b4-18aa-4071-b115-1df3f3a0cb1c";
            var first = CreateStage(sharedId, 1, Difficulty.Easy);
            var second = CreateStage(sharedId, 2, Difficulty.Easy);

            string sql = StageSeedSqlExporter.BuildSeedSql(new[] { first, second }, out var errors);

            Assert.That(sql, Is.Null);
            Assert.That(errors, Has.Some.Contains("Trùng Id"));
        }

        [Test]
        public void BuildSeedSql_FailsWhenDuplicateDifficultyAndStageNumber()
        {
            var first = CreateStage("6f2174b4-18aa-4071-b115-1df3f3a0cb1c", 1, Difficulty.Normal);
            var second = CreateStage("b2733fcc-d666-4ef4-9d26-05ad1ca0368d", 1, Difficulty.Normal);

            string sql = StageSeedSqlExporter.BuildSeedSql(new[] { first, second }, out var errors);

            Assert.That(sql, Is.Null);
            Assert.That(errors, Has.Some.Contains("Trùng cặp"));
        }

        [Test]
        public void BuildSeedSql_FailsWhenStageNumberIsNonPositive()
        {
            var stage = CreateStage("6f2174b4-18aa-4071-b115-1df3f3a0cb1c", 0, Difficulty.Easy);

            string sql = StageSeedSqlExporter.BuildSeedSql(new[] { stage }, out var errors);

            Assert.That(sql, Is.Null);
            Assert.That(errors, Has.Some.Contains("StageNumber phải lớn hơn 0"));
        }
    }
}
