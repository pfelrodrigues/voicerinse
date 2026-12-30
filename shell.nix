let
  source = builtins.fetchTarball {
    url = "https://github.com/NixOS/nixpkgs/archive/08188e72276848880a783b2a36619fe3766f3173.tar.gz";
    sha256 = "sha256-RyqXT19cGiIB62mtaHsO+FqelbvC+LbF0q211xQyCxY=";
  };
  pkgs = import source { };
  tools = with pkgs; [
    actionlint
    brotli
    clang
    deadnix
    dotnetCorePackages.sdk_10_0
    ffmpeg-headless
    gitMinimal
    gitleaks
    hk
    jq
    markdownlint-cli2
    mise
    shellcheck
    statix
    taplo
    yamllint
    yt-dlp
    zlib
  ];
in
pkgs.mkShell {
  packages = tools;

  shellHook = ''
    export PATH="${pkgs.lib.makeBinPath tools}:$PATH"
  '';

  DisableImplicitLibraryPacksFolder = "true";
  MISE_DISABLE_TOOLS = "dotnet";
  VOICERINSE_NIX_SHELL = "1";
  SSL_CERT_FILE = "${pkgs.cacert}/etc/ssl/certs/ca-bundle.crt";

  LD_LIBRARY_PATH = pkgs.lib.makeLibraryPath (with pkgs; [
    icu
    openssl
    stdenv.cc.cc.lib
    zlib
  ]);
}
