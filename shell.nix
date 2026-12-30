let
  source = builtins.fetchTarball {
    url = "https://github.com/NixOS/nixpkgs/archive/08188e72276848880a783b2a36619fe3766f3173.tar.gz";
    sha256 = "sha256-RyqXT19cGiIB62mtaHsO+FqelbvC+LbF0q211xQyCxY=";
  };
  pkgs = import source { };
in
pkgs.mkShell {
  packages = with pkgs; [
    brotli
    clang
    dotnetCorePackages.sdk_10_0
    ffmpeg-headless
    yt-dlp
    zlib
  ];

  LD_LIBRARY_PATH = pkgs.lib.makeLibraryPath (with pkgs; [
    icu
    openssl
    stdenv.cc.cc.lib
    zlib
  ]);
}
