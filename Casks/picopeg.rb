cask "picopeg" do
  version "1.2.7,13"
  sha256 "27955f8a74300a4ca72a6312e0551b0a018b029c43fe286e272aca67bbbdd789"

  name "PicoPeg"
  desc "Screen annotation, region recording and screenshot clothesline"
  homepage "https://github.com/ricardo0wu/PicoPeg"

  url "https://github.com/ricardo0wu/PicoPeg/releases/download/v#{version.csv.first}/PicoPeg-v#{version.csv.first}-macOS-arm64.dmg"
  depends_on arch: :arm64
  depends_on macos: ">= :sonoma"

  app "PicoPeg.app"

  zap trash: [
    "~/Library/Preferences/com.screenmark.app.plist"
  ]
end
