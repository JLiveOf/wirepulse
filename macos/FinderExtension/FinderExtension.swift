import AppKit
import FinderSync

final class FinderExtension: FIFinderSync {
    private let desktop = FileManager.default.urls(for: .desktopDirectory, in: .userDomainMask)[0].standardizedFileURL
    private let editNotification = Notification.Name("dev.wirepulse.macos.editDesktop")

    override init() {
        super.init()
        FIFinderSyncController.default().directoryURLs = Set([desktop])
    }

    override func menu(for menuKind: FIMenuKind) -> NSMenu? {
        guard menuKind == .contextualMenuForContainer,
              FIFinderSyncController.default().targetedURL()?.standardizedFileURL == desktop else { return nil }
        let menu = NSMenu()
        let spanish = Locale.preferredLanguages.first?.hasPrefix("es") == true
        let item = NSMenuItem(title: spanish ? "Editar escritorio con WirePulse" : "Edit desktop with WirePulse",
                              action: #selector(editDesktop(_:)), keyEquivalent: "")
        item.target = self
        menu.addItem(item)
        return menu
    }

    @objc private func editDesktop(_ sender: Any?) {
        if !NSRunningApplication.runningApplications(withBundleIdentifier: "dev.wirepulse.macos").isEmpty {
            DistributedNotificationCenter.default().post(name: editNotification, object: "WirePulse")
            return
        }
        let app = Bundle.main.bundleURL.deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
        let configuration = NSWorkspace.OpenConfiguration()
        configuration.arguments = ["--edit-desktop"]
        NSWorkspace.shared.openApplication(at: app, configuration: configuration) { _, error in
            if let error { NSLog("WirePulse Finder action: %@", error.localizedDescription) }
        }
    }
}
