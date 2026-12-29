cask "picopeg" do
  version "1.2.6,12"
  sha256 "967cb3fe5fd4724fd809d26b3079ec9c2bdc79d3c8e5c4893bddb5fc4eade021"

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
