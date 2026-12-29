cask "picopeg" do
  version "1.2.8,14"
  sha256 "5f02f8190dfbfc5ff896f1c47467896b5219996f904a44004e88ce1551883c60"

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
