using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ChasingLight.Editor
{
    /// <summary>
    /// Xuất danh sách toàn bộ StageAsset trong project thành file SQL seed_stages.sql
    /// để đồng bộ ID, số màn và độ khó với bảng public.stages trên Supabase.
    /// </summary>
    public static class StageSeedSqlExporter
    {
        [MenuItem("Chasing Light/Export Seed Stages SQL")]
        public static void ExportSeedSql()
        {
            var stages = AssetDatabase.FindAssets("t:StageAsset")
                .Select(guid => AssetDatabase.LoadAssetAtPath<StageAsset>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(stage => stage != null)
                .ToList();

            string sql = BuildSeedSql(stages, out var errors);
            if (errors.Count > 0 || string.IsNullOrEmpty(sql))
            {
                string errorSummary = string.Join("\n• ", errors);
                Debug.LogError($"[StageSeedSqlExporter] Không thể xuất seed_stages.sql:\n• {errorSummary}");
                EditorUtility.DisplayDialog(
                    "Export Seed Stages SQL thất bại",
                    $"Vui lòng sửa các lỗi sau trước khi xuất:\n\n• {errorSummary}",
                    "Đóng");
                return;
            }

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
            string siblingBackendDir = Path.GetFullPath(Path.Combine(projectRoot, "..", "Chasing-Light-BE"));
            string defaultDirectory = Directory.Exists(siblingBackendDir) ? siblingBackendDir : projectRoot;

            string savePath = EditorUtility.SaveFilePanel(
                "Lưu file seed_stages.sql cho Backend",
                defaultDirectory,
                "seed_stages",
                "sql");

            if (string.IsNullOrEmpty(savePath))
                return;

            File.WriteAllText(savePath, sql, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            Debug.Log($"[StageSeedSqlExporter] Đã xuất {stages.Count} màn chơi ra: {savePath}");
            EditorUtility.DisplayDialog(
                "Export thành công",
                $"Đã xuất {stages.Count} màn chơi ra:\n{savePath}",
                "OK");
        }

        /// <summary>
        /// Kiểm tra hợp lệ và tạo nội dung SQL upsert cho danh sách StageAsset.
        /// </summary>
        public static string BuildSeedSql(IEnumerable<StageAsset> stages, out List<string> errors)
        {
            errors = new List<string>();
            if (stages == null)
            {
                errors.Add("Danh sách StageAsset đang null.");
                return null;
            }

            var validAssets = stages.Where(s => s != null).ToList();
            if (validAssets.Count == 0)
            {
                errors.Add("Không tìm thấy StageAsset nào trong project.");
                return null;
            }

            var sorted = validAssets
                .OrderBy(s => (int)s.Difficulty)
                .ThenBy(s => s.StageNumber)
                .ThenBy(s => s.Id, StringComparer.Ordinal)
                .ToList();

            var seenIds = new HashSet<Guid>();
            var seenSlots = new HashSet<(Difficulty difficulty, int stageNumber)>();
            var rows = new List<(Guid id, int stageNumber, Difficulty difficulty)>(sorted.Count);

            foreach (var stage in sorted)
            {
                string label = string.IsNullOrEmpty(stage.name)
                    ? $"{stage.Difficulty} Stage {stage.StageNumber}"
                    : stage.name;

                if (!Guid.TryParse(stage.Id, out var parsedId) || parsedId == Guid.Empty)
                {
                    errors.Add($"[{label}] Id '{stage.Id}' không phải GUID hợp lệ.");
                    continue;
                }

                if (stage.StageNumber <= 0)
                {
                    errors.Add($"[{label}] StageNumber phải lớn hơn 0 (hiện tại: {stage.StageNumber}).");
                }

                if (!seenIds.Add(parsedId))
                {
                    errors.Add($"[{label}] Trùng Id '{parsedId:D}'.");
                }

                if (!seenSlots.Add((stage.Difficulty, stage.StageNumber)))
                {
                    errors.Add($"[{label}] Trùng cặp ({stage.Difficulty}, Stage {stage.StageNumber}).");
                }

                rows.Add((parsedId, stage.StageNumber, stage.Difficulty));
            }

            if (errors.Count > 0)
                return null;

            var sb = new StringBuilder();
            sb.Append("-- ============================================================\n");
            sb.Append($"-- Sync {rows.Count} Stages to Supabase (table: stages)\n");
            sb.Append("-- Difficulty: 0 = Easy, 1 = Normal/Medium, 2 = Hard\n");
            sb.Append("-- ============================================================\n");
            sb.Append("INSERT INTO public.stages (id, stage_number, difficulty, created_at)\n");
            sb.Append("VALUES\n");

            for (int i = 0; i < rows.Count; i++)
            {
                var (id, stageNumber, difficulty) = rows[i];
                string comma = i < rows.Count - 1 ? "," : string.Empty;
                sb.Append($"  ('{id:D}', {stageNumber}, {(int)difficulty}, now()){comma} -- {difficulty} Stage {stageNumber}\n");
            }

            sb.Append("ON CONFLICT (id) DO UPDATE SET\n");
            sb.Append("  stage_number = EXCLUDED.stage_number,\n");
            sb.Append("  difficulty = EXCLUDED.difficulty;\n");

            return sb.ToString();
        }
    }
}
