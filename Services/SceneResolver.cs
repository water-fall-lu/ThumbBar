using System;
using System.Collections.Generic;
using System.Linq;
using ThumbBar.Models;

namespace ThumbBar.Services;

public sealed record ResolvedBarEntry(
    SceneEntry Entry,
    string SourceSceneId,
    string SourceSceneName,
    bool IsFromReference);

public sealed class SceneResolver
{
    public SceneProfile ResolveSceneForProcess(AppConfig config, string? processName)
    {
        if (!string.IsNullOrWhiteSpace(processName))
        {
            var matched = config.Scenes.FirstOrDefault(s =>
                s.Kind == SceneKind.AppSpecific &&
                s.ProcessNames.Any(p => string.Equals(p.Trim(), processName.Trim(), StringComparison.OrdinalIgnoreCase)));
            if (matched != null) return matched;
        }

        return config.Scenes.FirstOrDefault(s => s.Kind == SceneKind.GlobalDefault)
            ?? config.Scenes.First();
    }

    /// <summary>
    /// Flattens a SceneProfile's entries in order, expanding Synced SceneReference blocks in-place
    /// while preventing cycles via visited set.
    /// </summary>
    public List<ResolvedBarEntry> FlattenEntries(AppConfig config, SceneProfile scene)
    {
        var result = new List<ResolvedBarEntry>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { scene.Id };
        FlattenRecursive(config, scene, isFromRef: false, visited, result);
        return result;
    }

    private static void FlattenRecursive(
        AppConfig config,
        SceneProfile current,
        bool isFromRef,
        HashSet<string> visited,
        List<ResolvedBarEntry> output)
    {
        foreach (var entry in current.Entries)
        {
            if (entry.Kind == SceneEntryKind.SceneReference)
            {
                if (string.IsNullOrWhiteSpace(entry.ReferencedSceneId)) continue;
                if (visited.Contains(entry.ReferencedSceneId)) continue;

                var target = config.Scenes.FirstOrDefault(s => s.Id == entry.ReferencedSceneId);
                if (target == null) continue;

                visited.Add(target.Id);
                FlattenRecursive(config, target, isFromRef: true, visited, output);
                visited.Remove(target.Id);
            }
            else if (entry.Kind == SceneEntryKind.Action && entry.Action != null)
            {
                output.Add(new ResolvedBarEntry(entry, current.Id, current.Name, isFromRef));
            }
            else if (entry.Kind == SceneEntryKind.Folder)
            {
                output.Add(new ResolvedBarEntry(entry, current.Id, current.Name, isFromRef));
            }
        }
    }

    /// <summary>
    /// Returns true if inserting a reference to candidateTargetId inside ownerSceneId would create a cycle.
    /// </summary>
    public bool WouldCreateCycle(AppConfig config, string ownerSceneId, string candidateTargetId)
    {
        if (string.Equals(ownerSceneId, candidateTargetId, StringComparison.OrdinalIgnoreCase))
            return true;

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return CanReach(config, candidateTargetId, ownerSceneId, visited);
    }

    private static bool CanReach(AppConfig config, string currentId, string targetId, HashSet<string> visited)
    {
        if (!visited.Add(currentId)) return false;
        var scene = config.Scenes.FirstOrDefault(s => s.Id == currentId);
        if (scene == null) return false;

        foreach (var entry in scene.Entries)
        {
            if (entry.Kind != SceneEntryKind.SceneReference || string.IsNullOrWhiteSpace(entry.ReferencedSceneId))
                continue;

            if (string.Equals(entry.ReferencedSceneId, targetId, StringComparison.OrdinalIgnoreCase))
                return true;

            if (CanReach(config, entry.ReferencedSceneId, targetId, visited))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Detaches a Synced SceneReference entry in-place into independent cloned entries.
    /// </summary>
    public bool DetachReferenceToCopy(AppConfig config, SceneProfile ownerScene, string referenceEntryId)
    {
        int idx = ownerScene.Entries.FindIndex(e => e.Id == referenceEntryId && e.Kind == SceneEntryKind.SceneReference);
        if (idx < 0) return false;

        var refEntry = ownerScene.Entries[idx];
        var target = config.Scenes.FirstOrDefault(s => s.Id == refEntry.ReferencedSceneId);
        if (target == null)
        {
            ownerScene.Entries.RemoveAt(idx);
            return true;
        }

        var flattened = FlattenEntries(config, target);
        var clonedEntries = flattened.Select(f => f.Entry.Clone(newId: true)).ToList();
        ownerScene.Entries.RemoveAt(idx);
        ownerScene.Entries.InsertRange(idx, clonedEntries);
        return true;
    }

    /// <summary>
    /// Batch-pushes a cloned Action or Folder entry to multiple selected scenes.
    /// </summary>
    public int BatchPushEntryToScenes(AppConfig config, SceneEntry sourceEntry, IEnumerable<string> targetSceneIds)
    {
        int count = 0;
        var idSet = new HashSet<string>(targetSceneIds, StringComparer.OrdinalIgnoreCase);
        foreach (var scene in config.Scenes)
        {
            if (!idSet.Contains(scene.Id)) continue;
            scene.Entries.Add(sourceEntry.Clone(newId: true));
            count++;
        }
        return count;
    }
}
