# Use Microsoft's reference assemblies, not APIs specific to Mono.
refs=/src/refs/build/.NETFramework/v4.8
mcs48() {
    mcs -noconfig -nostdlib -r:"$refs/mscorlib.dll" -r:"$refs/System.dll" -r:"$refs/System.Core.dll" -r:"$refs/System.Xml.dll" -r:"$refs/System.Drawing.dll" -r:"$refs/System.Windows.Forms.dll" "$@"
}
