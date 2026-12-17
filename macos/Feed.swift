import Foundation

struct Snapshot: Sendable {
    struct Chat: Identifiable, Sendable {
        let id: UUID
        let title: String
        let state: String
        let date: Date
    }
    struct Window: Sendable {
        let minutes: Int
        let left: Int
        let reset: Date
        var name: String { minutes == 10080 ? "Неделя" : minutes % 60 == 0 ? "\(minutes / 60) ч" : "\(minutes) мин" }
    }
    var chats = [Chat]()
    var limits = [Window]()
    var measured = Date.distantPast
}

enum LocalFeed {
    private static func lines(_ url: URL, maxBytes: Int) -> [Data] {
        let resource = try? url.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
        guard resource?.isRegularFile == true, resource?.isSymbolicLink != true,
              let file = try? FileHandle(forReadingFrom: url) else { return [] }
        defer { try? file.close() }
        do {
            let count = try file.seekToEnd()
            let offset = count > maxBytes ? count - UInt64(maxBytes) : 0
            try file.seek(toOffset: offset)
            let data = try file.read(upToCount: maxBytes) ?? Data()
            return data.split(separator: UInt8(10), omittingEmptySubsequences: false)
                .dropFirst(offset > 0 ? 1 : 0)
                .filter { !$0.isEmpty && $0.count < 65536 }
                .map { Data($0) }
        } catch { return [] }
    }

    private typealias Object = [String: Any]
    private static func object(_ data: Data) -> Object? {
        try? JSONSerialization.jsonObject(with: data) as? Object
    }
    private static func window(_ value: Any?) -> Snapshot.Window? {
        guard let data = value as? Object, let pct = data["used_percent"] as? Double,
              let minutes = data["window_minutes"] as? Int, minutes > 0,
              let seconds = data["resets_at"] as? Double, seconds > Date.now.timeIntervalSince1970 else { return nil }
        return Snapshot.Window(minutes: minutes, left: Int((100 - min(100, max(0, pct))).rounded()),
                               reset: Date(timeIntervalSince1970: seconds))
    }

    static func scan(root: URL) -> Snapshot {
        var result = Snapshot()
        let fm = FileManager.default
        var titles = [UUID: String]()
        for line in lines(root.appendingPathComponent("session_index.jsonl"), maxBytes: 2_097_152) {
            guard let item = object(line), let key = item["id"] as? String, let id = UUID(uuidString: key),
                  let title = item["thread_name"] as? String else { continue }
            titles[id] = String(title.prefix(140)).replacingOccurrences(of: "\n", with: " ")
        }
        let dir = root.appendingPathComponent("sessions")
        let prefix = dir.resolvingSymlinksInPath().path + "/"
        let keys: Set<URLResourceKey> = [.contentModificationDateKey, .isSymbolicLinkKey, .isRegularFileKey]
        guard let list = fm.enumerator(at: dir, includingPropertiesForKeys: Array(keys),
                                       options: [.skipsHiddenFiles, .skipsPackageDescendants]) else { return result }
        var files = [(URL, Date)]()
        for case let file as URL in list {
            if list.level > 4 { list.skipDescendants(); continue }
            guard file.pathExtension == "jsonl", file.lastPathComponent.hasPrefix("rollout-"),
                  let info = try? file.resourceValues(forKeys: keys), info.isRegularFile == true,
                  info.isSymbolicLink != true, let date = info.contentModificationDate else { continue }
            files.append((file, date))
        }
        let iso = ISO8601DateFormatter()
        iso.formatOptions = [.withInternetDateTime,.withFractionalSeconds]
        for (file, date) in files.sorted(by: { $0.1 > $1.1 }).prefix(20) {
            guard file.resolvingSymlinksInPath().path.hasPrefix(prefix),
                  let id = UUID(uuidString: String(file.deletingPathExtension().lastPathComponent.suffix(36))) else { continue }
            if let fileHandle = try? FileHandle(forReadingFrom: file) {
                let header = (try? fileHandle.read(upToCount: 4096)) ?? Data()
                try? fileHandle.close()
                if String(decoding: header, as: UTF8.self).contains("\"source\":{\"subagent\"") { continue }
            }
            var state: String?
            for line in lines(file, maxBytes: 524288).reversed() {
                let head = String(decoding: line.prefix(180), as: UTF8.self)
                guard head.contains("\"type\":\"event_msg\"") else { continue }
                if state == nil {
                    if head.contains("\"task_complete\"") { state = "Готово" }
                    else if head.contains("\"turn_aborted\"") { state = "Прервана" }
                    else if head.contains("\"task_started\"") || head.contains("\"token_count\"") {
                        state = Date.now.timeIntervalSince(date) < 2400 ? "В работе" : "Недавняя"
                    }
                }
                guard head.contains("\"token_count\""), let entry = object(line),
                      let payload = entry["payload"] as? Object, let limits = payload["rate_limits"] as? Object,
                      (limits["limit_id"] as? String ?? "codex") == "codex",
                      let stamp = entry["timestamp"] as? String, let ts = iso.date(from: stamp) ?? ISO8601DateFormatter().date(from: stamp) else { continue }
                if ts > result.measured {
                    result.limits = ["primary","secondary"].compactMap { window(limits[$0]) }
                    result.measured = ts
                }
                break
            }
            result.chats.append(.init(id:id, title:titles[id] ?? "Диалог Codex", state:state ?? "Недавняя", date:date))
            if result.chats.count >= 8 && result.measured != .distantPast && Date.now.timeIntervalSince(date) > 2400 { break }
        }
        result.chats.sort { a,b in
            if (a.state == "В работе") != (b.state == "В работе") { return a.state == "В работе" }
            return a.date > b.date
        }
        return result
    }
}
