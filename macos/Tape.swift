import AppKit
import SwiftUI
import Carbon.HIToolbox
import ServiceManagement

enum Page: Int, CaseIterable {
    case music, tasks, limits, settings
    var icon: String { ["music.note","terminal","gauge","gearshape"][rawValue] }
    var name: String { ["Музыка","Задачи","Лимиты","Настройки"][rawValue] }
    var tint: Color { [.yellow,.purple,.mint,.white][rawValue] }
}

@MainActor final class Edge: NSObject, NSApplicationDelegate, ObservableObject {
    @Published var open = false
    @Published var page: Page?
    @Published var pinned = false
    @Published var feed = Snapshot()
    @Published var codex = UserDefaults.standard.bool(forKey:"codexEnabled")
    @Published var note = ""
    @Published var screenIndex = 0
    @Published var position = UserDefaults.standard.integer(forKey:"position")
    @Published var login = SMAppService.mainApp.status == .enabled
    private var hotKey: EventHotKeyRef?
    private var status: NSStatusItem?
    private var timer: Timer?
    private var lastOver = Date.distantPast
    private var nextRead = Date.distantPast
    private var reading = false
    let panel = NSPanel(contentRect: NSRect(x:0,y:0,width:400,height:440),
                        styleMask:[.borderless,.nonactivatingPanel], backing:.buffered,defer:false)

    func applicationDidFinishLaunching(_ notification: Notification) {
        panel.level = .floating
        panel.hidesOnDeactivate = false
        panel.isOpaque = false
        panel.hasShadow = false
        panel.backgroundColor = .clear
        panel.collectionBehavior = [.canJoinAllSpaces,.fullScreenAuxiliary]
        panel.contentView = NSHostingView(rootView: Widget(edge:self))
        screenIndex = UserDefaults.standard.integer(forKey:"display")
        place()
        panel.ignoresMouseEvents = true
        panel.orderFrontRegardless()
        status = NSStatusBar.system.statusItem(withLength:NSStatusItem.squareLength)
        status?.button?.image = NSImage(systemSymbolName:"music.note.list",accessibilityDescription:"TapeEdge")
        let menu = NSMenu()
        for (text, action) in [("Музыка    ⌃⌥M",#selector(toggle)),("Настройки",#selector(settings)),("Перенести сюда",#selector(here)),("Свернуть",#selector(collapse)),("Выйти",#selector(quit))] {
            menu.addItem(withTitle:text,action:action,keyEquivalent:"").target = self
        }
        status?.menu = menu
        var type = EventTypeSpec(eventClass: OSType(kEventClassKeyboard),eventKind:UInt32(kEventHotKeyPressed))
        InstallEventHandler(GetApplicationEventTarget(),{_,_,_ in
            Task { @MainActor in (NSApp.delegate as? Edge)?.toggle() }
            return noErr
        },1,&type,nil,nil)
        let key = EventHotKeyID(signature:0x54415045,id:1)
        if RegisterEventHotKey(UInt32(kVK_ANSI_M), UInt32(controlKey | optionKey),key,GetApplicationEventTarget(),0,&hotKey) != noErr {
            note = "Сочетание занято. Откройте плеер из меню."
        }
        timer = Timer.scheduledTimer(withTimeInterval:0.045,repeats:true){ [weak self] _ in
            Task { @MainActor in self?.tick() }
        }
        NotificationCenter.default.addObserver(self,selector:#selector(place),name:NSApplication.didChangeScreenParametersNotification,object:nil)
    }
    @objc func place() {
        let screens = NSScreen.screens
        guard !screens.isEmpty else { return }
        if !screens.indices.contains(screenIndex) { screenIndex = 0 }
        let box = screens[screenIndex].visibleFrame
        let mid = position == 1 ? box.maxY - 220 : position == 2 ? box.minY + 220 : box.midY
        panel.setFrameOrigin(NSPoint(x:box.maxX-400,y:mid-220))
        UserDefaults.standard.set(screenIndex,forKey:"display")
        UserDefaults.standard.set(position,forKey:"position")
    }
    @objc func here() {
        screenIndex = NSScreen.screens.firstIndex { $0.frame.contains(NSEvent.mouseLocation) } ?? 0
        position = 0; place(); settings()
    }
    func select(_ p: Page, pin: Bool) {
        if pin && page == p && pinned { collapse(); return }
        open = true; pinned = pin; page = p; lastOver = .now
        panel.orderFrontRegardless()
    }
    @objc func toggle() { select(.music,pin:true) }
    @objc func settings() { select(.settings,pin:true) }
    @objc func collapse() { open = false; page = nil; pinned = false; panel.ignoresMouseEvents = true }
    @objc func quit() { NSApp.terminate(nil) }

    func tick() {
        let p = panel.convertPoint(fromScreen:NSEvent.mouseLocation)
        let inside = panel.frame.contains(NSEvent.mouseLocation)
        let dot = p.x >= 380 && abs(p.y-220)<18
        let rail = open && p.x >= 326 && p.y>62 && p.y<378
        let card = open && page != nil && p.x>10 && abs(p.y-220)<174
        let over = inside && (dot || rail || card)
        if panel.ignoresMouseEvents == over { panel.ignoresMouseEvents = !over }
        if over {
            lastOver = .now
            if !open { open = true }
        } else if open && !pinned && Date.now.timeIntervalSince(lastOver)>0.26 { collapse() }
        if codex && open && !reading && Date.now >= nextRead {
            nextRead = Date.now.addingTimeInterval(8)
            reading = true
            let root = ProcessInfo.processInfo.environment["CODEX_HOME"].map { URL(fileURLWithPath:$0) } ?? FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent(".codex")
            Task {
                let info = await Task.detached(priority:.utility){ LocalFeed.scan(root:root) }.value
                if codex { feed = info }
                reading = false
            }
        }
    }
    func enable(_ on: Bool) {
        codex = on; UserDefaults.standard.set(on,forKey:"codexEnabled")
        feed = Snapshot(); nextRead = .distantPast
    }
    func musicKey(_ command: Int) {
        guard CGPreflightPostEventAccess() || CGRequestPostEventAccess() else {
            note = "Для медиаклавиш нужен доступ в разделе «Универсальный доступ» macOS."
            return
        }
        note = ""
        for state in [0xA,0xB] {
            let code = state << 8
            let event = NSEvent.otherEvent(with:.systemDefined,location:.zero,modifierFlags:NSEvent.ModifierFlags(rawValue:UInt(code)),
                                  timestamp:ProcessInfo.processInfo.systemUptime,windowNumber:0,context:nil,subtype:8,data1:(command << 16) | code,data2:-1)
            event?.cgEvent?.post(tap:.cghidEventTap)
        }
    }
    func yandex() {
        for name in ["Яндекс Музыка","Yandex Music","Яндекс.Музыка"] {
            let app = URL(fileURLWithPath:"/Applications/"+name+".app")
            if FileManager.default.fileExists(atPath:app.path) {
                NSWorkspace.shared.openApplication(at:app,configuration:.init(),completionHandler:nil);return
            }
        }
        link("https://music.yandex.ru/")
    }
    func link(_ value: String) {
        if let url = URL(string:value) { NSWorkspace.shared.open(url) }
    }
    func setLogin(_ enabled:Bool) {
        do {
            if enabled { try SMAppService.mainApp.register() }
            else { try SMAppService.mainApp.unregister() }
            login = SMAppService.mainApp.status == .enabled
            note = enabled && !login ? "Подтвердите автозапуск в настройках macOS." : ""
        } catch { note = "Переместите приложение в «Программы» и проверьте объекты входа." }
    }
}

struct Widget: View {
    @ObservedObject var edge: Edge
    let base = Color(red:0.032,green:0.035,blue:0.044)
    var body: some View {
        ZStack(alignment:.trailing) {
            if edge.open {
                if let p = edge.page {
                    VStack(alignment:.leading,spacing:13){
                        HStack{
                            Circle().fill(p.tint).frame(width:7,height:7)
                            Text(p == .tasks || p == .limits ? p.name+" Codex" : p.name).fontWeight(.semibold)
                            Spacer()
                            Button { edge.pinned.toggle() } label:{ Image(systemName:edge.pinned ? "pin.fill":"pin") }
                            Button { edge.collapse() } label:{ Image(systemName:"xmark") }
                        }
                        Divider()
                        content(p)
                    }
                    .padding(18).frame(width:321).background(base,in:RoundedRectangle(cornerRadius:23))
                    .padding(.trailing,54).transition(.move(edge:.trailing).combined(with:.opacity))
                }
                VStack(spacing:11){
                    ForEach(Page.allCases,id:\.rawValue){ p in
                        Button{edge.select(p,pin:true)} label:{
                            VStack(spacing:5){
                                ZStack{
                                    Circle().stroke(Color.white.opacity(0.13),lineWidth:3)
                                    Circle().trim(from:0,to:p == .limits ? CGFloat(edge.feed.limits.first?.left ?? 0)/100 : 1)
                                        .stroke(p.tint,style:StrokeStyle(lineWidth:3,lineCap:.round)).rotationEffect(.degrees(-90))
                                    Image(systemName:p.icon).font(.system(size:16,weight:.medium))
                                }.frame(width:38,height:38)
                                Text(p == .limits && !edge.feed.limits.isEmpty ? "\(edge.feed.limits[0].left)%" : p.name)
                                    .font(.system(size:10,weight:.medium))
                            }.frame(width:69,height:65).contentShape(Rectangle())
                        }.onHover { inside in
                            if inside && !edge.pinned { edge.select(p,pin:false) }
                        }
                    }
                }.padding(.vertical,14).padding(.trailing,17).background(base,in:RoundedRectangle(cornerRadius:24))
                 .offset(x:17).transition(.move(edge:.trailing))
            } else {
                Capsule().fill(base).frame(width:34,height:30).overlay(Circle().fill(.white).frame(width:6,height:6).offset(x:-7))
                  .offset(x:14)
            }
        }
        .frame(width:400,height:440,alignment:.trailing)
        .buttonStyle(.plain).foregroundColor(.white).preferredColorScheme(.dark)
        .animation(.easeOut(duration:0.19),value:edge.open)
        .animation(.easeInOut(duration:0.17),value:edge.page)
    }
    @ViewBuilder func content(_ p:Page) -> some View {
        switch p {
        case .music:
            Button(action:edge.yandex){Label("Открыть Яндекс Музыку",systemImage:"music.note").foregroundColor(.yellow)}
            HStack(spacing:28){
                Spacer()
                ForEach([18,16,17],id:\.self){ code in
                    Button{edge.musicKey(code)} label:{
                        Image(systemName:code == 18 ? "backward.end.fill" : code == 17 ? "forward.end.fill" : "playpause.fill")
                            .font(.title2).frame(width:42,height:42).background(.white.opacity(0.12),in:Circle())
                    }
                }
                Spacer()
            }
            Text(edge.note.isEmpty ? "Медиаклавиши управляют активным плеером macOS." : edge.note).font(.caption).foregroundColor(.secondary).fixedSize(horizontal:false,vertical:true)
        case .tasks, .limits:
            if !edge.codex {
                Text("Разрешите локальное чтение названий чатов, статусов и лимитов Codex.").fixedSize(horizontal:false,vertical:true)
                Button("Включить Codex"){edge.enable(true)}.foregroundColor(.mint)
                policy
            } else if p == .tasks {
                if edge.feed.chats.isEmpty { Text("Нет недавних задач").foregroundColor(.secondary) }
                ForEach(Array(edge.feed.chats.prefix(3))){job in
                    Button{edge.link("codex://threads/"+job.id.uuidString.lowercased())} label:{
                        VStack(alignment:.leading,spacing:4){
                            Text(job.title).lineLimit(1)
                            Text(job.state+"  ·  "+job.date.formatted(date:.abbreviated,time:.shortened)).font(.caption).foregroundColor(.secondary)
                        }
                    }
                }
            } else {
                if edge.feed.limits.isEmpty { Text("Нет свежих данных о лимитах").foregroundColor(.secondary) }
                ForEach(edge.feed.limits.indices,id:\.self){ index in
                    let limit = edge.feed.limits[index]
                    HStack { Text(limit.name);Spacer();Text("\(limit.left)%").foregroundColor(.mint) }
                    ProgressView(value:Double(limit.left),total:100).tint(.mint)
                    Text("Сброс "+limit.reset.formatted(date:.abbreviated,time:.shortened)).font(.caption)
                }
                if !edge.feed.limits.isEmpty { Text("Остаток на "+edge.feed.measured.formatted(date:.abbreviated,time:.shortened)).font(.caption).foregroundColor(.secondary) }
            }
        case .settings:
            HStack {
                Text("Монитор")
                Picker("",selection:$edge.screenIndex){
                    ForEach(NSScreen.screens.indices,id:\.self){idx in Text("\(idx+1)").tag(idx)}
                }.labelsHidden().onChange(of:edge.screenIndex){_ in edge.place()}
            }
            Picker("",selection:$edge.position){
                Text("Сверху").tag(1);Text("По центру").tag(0);Text("Снизу").tag(2)
            }.labelsHidden().pickerStyle(.segmented).onChange(of:edge.position){_ in edge.place()}
            Toggle("Читать локальные данные Codex",isOn:Binding(get:{edge.codex},set:edge.enable))
            Toggle("Открывать при входе",isOn:Binding(get:{edge.login},set:edge.setLogin))
            if !edge.note.isEmpty { Text(edge.note).font(.caption).lineLimit(2) }
            HStack{
                Button("♡ Поддержать автора"){edge.link("https://tips.tips/000483753")}.foregroundColor(.mint)
                Spacer();Button("Связаться"){edge.link("mailto:mif@ai-forge.ru")}
            }
            policy
            Button("Выйти", action:edge.quit).foregroundColor(.secondary)
        }
    }
    var policy: some View {
        HStack{
            Button("Конфиденциальность"){edge.link("https://github.com/natural12341/TapeEdge/blob/main/PRIVACY.md")}
            Spacer()
            Button("Условия"){edge.link("https://github.com/natural12341/TapeEdge/blob/main/TERMS.md")}
        }.font(.caption).foregroundColor(.secondary)
    }
}

@main struct TapeApp {
    @MainActor static func main() {
        if CommandLine.arguments.contains("--self-check") {
            let fixture = URL(fileURLWithPath:CommandLine.arguments.last!)
            let snapshot = LocalFeed.scan(root:fixture)
            precondition(snapshot.chats.first?.title == "Demo" && snapshot.limits.first?.left == 75)
            print("Local metadata test passed")
            return
        }
        let app = NSApplication.shared
        let delegate = Edge()
        app.setActivationPolicy(.accessory)
        app.delegate = delegate
        withExtendedLifetime(delegate) { app.run() }
    }
}
