import Foundation
import CryptoKit

enum StableUpdateManifest {
 static func required(_ version: ReleaseVersion) -> Bool {
  version.pre.isEmpty && version >= ReleaseVersion("5.3.0")!
 }

 static func matches(_ asset: UpdateAsset, tag: String, name: String) -> Bool {
  guard UpdateManager.trusted(asset.browser_download_url),
        asset.name == name, let url = URL(string: asset.browser_download_url) else { return false }
  return url.path == "/JLiveOf/wirepulse/releases/download/\(tag)/\(name)"
 }

 private struct Manifest: Decodable {
  struct Asset: Decodable { let size: Int64; let sha256: String }
  let schema: Int, tag: String, commit: String, assets: [String: Asset]
 }

 private static func read(_ asset: UpdateAsset?, tag: String, name: String, limit: Int) async throws -> Data {
  guard let asset, asset.size > 0, asset.size <= Int64(limit),
        matches(asset, tag: tag, name: name), let url = URL(string: asset.browser_download_url) else {
   throw SceneAssets.failure("Falta el manifiesto firmado de la actualización.")
  }
  let (bytes, response) = try await URLSession.shared.bytes(from: url)
  guard (response as? HTTPURLResponse)?.statusCode == 200,
        response.expectedContentLength < 0 || response.expectedContentLength == asset.size else {
   throw SceneAssets.failure("Tamaño del manifiesto de actualización no válido.")
  }
  var result = Data()
  result.reserveCapacity(Int(asset.size))
  for try await byte in bytes {
   guard result.count < Int(asset.size) else { throw SceneAssets.failure("Tamaño del manifiesto de actualización no válido.") }
   result.append(byte)
  }
  guard result.count == Int(asset.size) else { throw SceneAssets.failure("Tamaño del manifiesto de actualización no válido.") }
  return result
 }

 static func verifiedHash(_ release: UpdateRelease) async throws -> String {
  guard let keyURL = Bundle.main.url(forResource: "update-root", withExtension: "pem") else {
   throw SceneAssets.failure("No se ha configurado la clave pública de actualizaciones.")
  }
  let key = try P256.Signing.PublicKey(pemRepresentation: String(contentsOf: keyURL, encoding: .utf8))
  async let manifestBytes = read(release.signedManifest, tag: release.tag, name: "UPDATE-MANIFEST.json", limit: 65536)
  async let signatureBytes = read(release.manifestSignature, tag: release.tag, name: "UPDATE-MANIFEST.sig", limit: 256)
  let (bytes, rawSignature) = try await (manifestBytes,signatureBytes)
  let signature = try P256.Signing.ECDSASignature(derRepresentation: rawSignature)
  guard key.isValidSignature(signature, for: bytes) else {
   throw SceneAssets.failure("Firma del manifiesto de actualización no válida.")
  }
  let manifest = try JSONDecoder().decode(Manifest.self, from: bytes)
  guard manifest.schema == 1, manifest.tag == release.tag,
        manifest.commit.range(of: "^[a-f0-9]{40}$", options: .regularExpression) != nil,
        let asset = manifest.assets[release.asset.name], asset.size == release.asset.size,
        matches(release.asset, tag: release.tag, name: release.asset.name),
        asset.sha256.range(of: "^[a-f0-9]{64}$", options: .regularExpression) != nil else {
   throw SceneAssets.failure("El manifiesto no corresponde a esta actualización.")
  }
  return asset.sha256
 }
}
