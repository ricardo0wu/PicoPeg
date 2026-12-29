cask "screenmark" do
  version "1.2.4"
  sha256 "b462e084f09496c71e971de05b4d886387683eb90eea261f4e53fb2fd136dadd"

  name "ScreenMark"
  desc "Presentify-style screen annotation, region recording, and screenshot clothesline for macOS"
  homepage "https://github.com/ricardo0wu/ScreenMark"

  url "https://github.com/ricardo0wu/ScreenMark/releases/download/v#{version}/ScreenMark-v#{version}-macOS-arm64.dmg"
  app "ScreenMark.app"

  zap trash: [
    "~/Library/Preferences/com.screenmark.app.plist"
  ]
end