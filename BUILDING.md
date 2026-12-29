# Building Cloud Simulator from a clean checkout

Windows 2.2.0 is a development candidate. Use a disposable checkout on ARM64 Linux with Bash, GCC, cpio, Python 3, curl, SHA-256 tools and rootless Podman. The guest assembly targets ARM64. Run from the repository root. Network access is needed for base images, packages and reference assemblies.

```bash
set -e
cd windows
podman build -t localhost/cloud-mono -f Containerfile .
podman build -t localhost/cloud-win-test -f Testfile .
podman build -t localhost/cloud-pack -f Toolsfile .
podman build -t localhost/cloud-installer -f Installerfile .
podman build -t localhost/cloud-vm -f Vmfile .
bash prepare-net48.sh
bash seeds.sh
cp ../examples/*.lab .
bash build.sh
bash manager-test.sh
```

The build produces CloudSimulator.exe, ApplyUpdate.exe and cloudctl.exe. Keep cloudctl.exe alongside CloudSimulator.exe. The manager tests run under Mono with Xvfb and QEMU. To run the quick test, prepopulate the local CirrOS cache. Skip the download if the verified image is already present.

```bash
set -e
image=cirros-0.6.3-x86_64-disk.img
mkdir -p /tmp/cloud-images
if [ ! -f "/tmp/cloud-images/$image" ]; then
  curl -fL "https://github.com/cirros-dev/cirros/releases/download/0.6.3/$image" -o "/tmp/cloud-images/$image"
fi
echo "7d6355852aeb6dbcd191bcda7cd74f1536cfe5cbf8a10495a7283a8396e4b75b  /tmp/cloud-images/$image" | sha256sum -c -
bash quick-test.sh
bash studio-test.sh
```

Run scripts sequentially. Legacy migration tests need historical installers, including unpublished development builds. Signed release tests require maintainer inputs. Neither is required to build the application. Windows installation, automatic restart and display scaling still need native verification.

For the Linux ARM64 prototype follow [Run on Linux](SOURCE-GUIDE.md#run-on-linux) and [Verify](SOURCE-GUIDE.md#verify) from the repository root.

## Third-party materials

- [QEMU](https://www.qemu.org/docs/master/about/license.html) is GPLv2 with component-specific terms. Keep runtime files and firmware outside source control.
- The [Debian](https://www.debian.org/legal/licenses/) and [CirrOS](https://github.com/cirros-dev/cirros) images contain separately licensed packages. Obtain them upstream. Seed files are guest configuration. They enable convenient local console access and are intended for isolated machines.
- [Lucide](https://lucide.dev/license) includes ISC and MIT notices. Preserve the full notices from node_modules/lucide-react/LICENSE with distributions containing those icons. Review bundled dependencies and artwork before distributing new binaries.
- Keep generated installers, signing keys, VM disks and caches out of commits. The public verification key is a build input.
