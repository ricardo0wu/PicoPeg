cask "screenmark" do
  version "1.2.3"
  sha256 "bbea51dd6accd484721b77893a2f01a92b33ce36e2b514fb8107c1f48e770bb7"

  name "ScreenMark"
  desc "Presentify-style screen annotation, region recording, and screenshot clothesline for macOS"
  homepage "https://github.com/ricardo0wu/ScreenMark"

  url "https://github.com/ricardo0wu/ScreenMark/releases/download/v#{version}/ScreenMark-v#{version}-macOS-arm64.dmg"
  app "ScreenMark.app"

  zap trash: [
    "~/Library/Preferences/com.screenmark.app.plist"
  ]
end