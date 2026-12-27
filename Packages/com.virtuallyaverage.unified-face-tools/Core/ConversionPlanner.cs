using System;
using System.Collections.Generic;
using K = UnifiedFaceTools.Core.TrackingKey;

namespace UnifiedFaceTools.Core
{
    /// <summary>
    /// Decides, from the blendshape names of one mesh, what each tracking key gets.
    /// It reads names only. It does not read or change a mesh.
    /// </summary>
    public static class ConversionPlanner
    {
        public static ConversionPlan Plan(IReadOnlyList<string> blendshapeNames, PlanOptions options = null)
        {
            if (blendshapeNames == null) throw new ArgumentNullException(nameof(blendshapeNames));
            options = options ?? new PlanOptions();
            var names = new NameIndex(blendshapeNames);

            var lips = FindLipReferences(names, options);
            var keys = new KeyPlan[TrackingKeys.Count];
            var generated = new List<GeneratedShape>();

            foreach (var key in TrackingKeys.All)
            {
                options.Overrides.TryGetValue(key, out var manual);
                var plan = PlanKey(key, names, options, manual, lips);
                keys[(int)key] = plan;
                if (plan.Generated != null) generated.Add(plan.Generated);
            }

            return new ConversionPlan
            {
                Keys = keys,
                Generated = generated,
                Lips = lips,
                SidePairs = FindSidePairs(names),
            };
        }

        static KeyPlan PlanKey(K key, NameIndex names, PlanOptions options, KeyOverride manual, LipReferences lips)
        {
            var rule = ArkitConversion.RuleFor(key);
            var keyName = TrackingKeys.Name(key);
            var plan = new KeyPlan { Key = key, Rule = rule };
            var multiplier = manual != null ? manual.Multiplier : 1f;
            var hasMultiplier = Math.Abs(multiplier - 1f) > 0.0001f;
            var hasManualSource = manual != null && !string.IsNullOrEmpty(manual.Source);

            if (manual != null && manual.Skip)
            {
                plan.Status = KeyStatus.Skipped;
                plan.Severity = PlanSeverity.Info;
                plan.Message = "Turned off by an override.";
                return plan;
            }

            // A blendshape with the key's name is kept as it is. A name in ARKit's own spelling is not that:
            // 'jawOpen' is the ARKit source for JawOpen, and the rule below reports it as such.
            var existing = names.Find(keyName);
            if (existing != null && !string.Equals(existing, keyName, StringComparison.Ordinal) && ArkitShapes.Contains(existing)) existing = null;
            if (existing != null)
            {
                plan.Status = KeyStatus.Existing;
                plan.Source = existing;
                plan.Output = existing;
                if (hasManualSource)
                {
                    Flag(plan, PlanSeverity.Error, $"The override source '{manual.Source}' is not used: the mesh already has a blendshape named '{existing}'.");
                }
                else if (hasMultiplier)
                {
                    Flag(plan, PlanSeverity.Warning, "The multiplier is not applied: the tool does not change a blendshape that is already on the mesh.");
                }
                return plan;
            }

            if (hasManualSource)
            {
                var manualSource = names.Find(manual.Source);
                if (manualSource != null)
                {
                    var side = manual.SplitSide && options.SplitSides ? TrackingKeys.SideOf(key) : FaceSide.Both;
                    var lip = options.SplitLips && lips.Available ? rule.Lip : LipHalf.Both;
                    Generate(plan, keyName, manualSource, side, lip, multiplier);
                    Flag(plan, PlanSeverity.Info, $"Source set by an override: '{manualSource}'.");
                    NoteWeakLipEvidence(plan, lips);
                    return plan;
                }

                // Fall through to the automatic rule, but keep the error visible
                Flag(plan, PlanSeverity.Error, $"The override source '{manual.Source}' is not on the mesh. The automatic source is used.");
            }

            if (rule.Category == CoverageCategory.None)
            {
                plan.Status = KeyStatus.NoSource;
                return plan;
            }

            var source = names.Find(rule.ArkitSource);
            if (source == null)
            {
                plan.Status = KeyStatus.MissingSource;
                Flag(plan, PlanSeverity.Info, $"The mesh has no '{rule.ArkitSource}' blendshape.");
                return plan;
            }

            plan.Source = source;

            if (rule.Category == CoverageCategory.Direct || rule.Category == CoverageCategory.Shared)
            {
                plan.Status = rule.Category == CoverageCategory.Direct ? KeyStatus.Direct : KeyStatus.Shared;
                plan.Output = source;
                if (hasMultiplier)
                {
                    Flag(plan, PlanSeverity.Warning, "The multiplier is not applied: this key uses the source blendshape as it is. Set the multiplier in the face tracking setup.");
                }
                return plan;
            }

            // Split
            string blocked = null;
            if (rule.Side != FaceSide.Both && !options.SplitSides) blocked = "The left/right split is off.";
            else if (rule.Lip != LipHalf.Both && !options.SplitLips) blocked = "The upper/lower split is off.";
            else if (rule.Lip != LipHalf.Both && !lips.Available)
            {
                blocked = "The upper/lower split needs a way to tell the lips apart: a blendshape for each lip, or a blendshape that opens the mouth. Set one in the converter.";
            }

            if (blocked != null)
            {
                plan.Status = KeyStatus.Combined;
                plan.Output = source;
                Flag(plan, PlanSeverity.Warning, blocked + $" '{source}' moves as one.");
                if (hasMultiplier) plan.Message += " The multiplier is not applied.";
                return plan;
            }

            Generate(plan, keyName, source, rule.Side, rule.Lip, multiplier);
            NoteWeakLipEvidence(plan, lips);
            return plan;
        }

        /// <summary>
        /// A mouth-open blendshape tells the lips apart less well than a blendshape for each lip: the mouth corners go
        /// with the lower lip. The result works, and the plan says which evidence was used so that it can be made better.
        /// </summary>
        static void NoteWeakLipEvidence(KeyPlan plan, LipReferences lips)
        {
            if (plan.Generated == null || plan.Generated.Lip == LipHalf.Both || lips.HasBothLips) return;
            Flag(plan, PlanSeverity.Info, $"The lips are told apart with the mouth-open blendshape '{lips.MouthOpen[0]}'. " +
                                          "A blendshape that moves only the upper lip and one that moves only the lower lip give a cleaner cut at the mouth corners.");
        }

        static void Generate(KeyPlan plan, string name, string source, FaceSide side, LipHalf lip, float weight)
        {
            plan.Status = KeyStatus.Generated;
            plan.Source = source;
            plan.Output = name;
            plan.Generated = new GeneratedShape { Name = name, Source = source, Side = side, Lip = lip, Weight = weight };
        }

        static void Flag(KeyPlan plan, PlanSeverity severity, string message)
        {
            if (severity < plan.Severity) return;
            plan.Severity = severity;
            plan.Message = message;
        }

        static LipReferences FindLipReferences(NameIndex names, PlanOptions options)
        {
            return new LipReferences
            {
                Upper = Resolve(names, options.UpperLipReferences, K.MouthUpperUpRight, K.MouthUpperUpLeft),
                Lower = Resolve(names, options.LowerLipReferences, K.MouthLowerDownRight, K.MouthLowerDownLeft),
                MouthOpen = Resolve(names, options.MouthOpenReferences, K.JawOpen),
            };
        }

        static List<string> Resolve(NameIndex names, List<string> manual, params K[] automatic)
        {
            var found = new List<string>();
            if (manual != null && manual.Count > 0)
            {
                foreach (var name in manual)
                {
                    var match = names.Find(name);
                    if (match != null && !found.Contains(match)) found.Add(match);
                }
                return found;
            }

            foreach (var key in automatic)
            {
                var match = names.Find(TrackingKeys.Name(key)) ?? names.Find(ArkitConversion.RuleFor(key).ArkitSource);
                if (match != null && !found.Contains(match)) found.Add(match);
            }
            return found;
        }

        /// <summary>Left and right blendshapes of the same movement that are both on the mesh.</summary>
        static List<SidePair> FindSidePairs(NameIndex names)
        {
            var pairs = new List<SidePair>();
            foreach (var key in TrackingKeys.All)
            {
                var rule = ArkitConversion.RuleFor(key);
                // Direct and shared sources are a whole blendshape for one side. A split source is one blendshape for both sides.
                if (rule.Category != CoverageCategory.Direct && rule.Category != CoverageCategory.Shared) continue;
                if (TrackingKeys.SideOf(key) != FaceSide.Right) continue;

                var keyName = TrackingKeys.Name(key);
                var leftKeyName = keyName.Substring(0, keyName.Length - "Right".Length) + "Left";
                if (!TrackingKeys.TryParse(leftKeyName, out var leftKey)) continue;

                var right = names.Find(keyName) ?? names.Find(rule.ArkitSource);
                var left = names.Find(leftKeyName) ?? names.Find(ArkitConversion.RuleFor(leftKey).ArkitSource);
                if (right == null || left == null) continue;
                // Two keys can share one source pair (BrowPinch and BrowLowerer both use browDown)
                if (pairs.Exists(p => p.Left == left && p.Right == right)) continue;
                pairs.Add(new SidePair { Left = left, Right = right });
            }
            return pairs;
        }

        /// <summary>Finds a blendshape by name: the exact name first, then with no regard to case. The first one wins.</summary>
        sealed class NameIndex
        {
            readonly HashSet<string> exact = new HashSet<string>(StringComparer.Ordinal);
            readonly Dictionary<string, string> anyCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public NameIndex(IReadOnlyList<string> names)
            {
                foreach (var name in names)
                {
                    if (string.IsNullOrEmpty(name)) continue;
                    exact.Add(name);
                    if (!anyCase.ContainsKey(name)) anyCase[name] = name;
                }
            }

            public string Find(string name)
            {
                if (string.IsNullOrEmpty(name)) return null;
                if (exact.Contains(name)) return name;
                return anyCase.TryGetValue(name, out var match) ? match : null;
            }
        }
    }
}
