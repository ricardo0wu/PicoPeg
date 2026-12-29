cask "screenmark" do
  version "1.2.5,10"
  sha256 "bc7946a5fd1f2a71922f34693b029a69c88c09d82ab78b21c9be8f9b7eb29aa8"

  name "ScreenMark"
  desc "Presentify-style screen annotation, region recording, and screenshot clothesline for macOS"
  homepage "https://github.com/ricardo0wu/ScreenMark"

  url "https://github.com/ricardo0wu/ScreenMark/releases/download/v#{version.csv.first}/ScreenMark-v#{version.csv.first}-macOS-arm64-build#{version.csv.second}.dmg"
  app "ScreenMark.app"

  zap trash: [
    "~/Library/Preferences/com.screenmark.app.plist"
  ]
end
