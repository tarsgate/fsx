open System
open System.IO

#r "System.Configuration"
open System.Configuration

#load "../src/Fsdk/Misc.fs"
#load "../src/Fsdk/Process.fs"
#load "../src/Fsdk/Git.fs"
#load "../src/Fsdk/Network.fs"

open Fsdk
open Fsdk.Process

let rootDir = Path.Combine(__SOURCE_DIRECTORY__, "..") |> DirectoryInfo

let githubRef = Environment.GetEnvironmentVariable "GITHUB_REF"

if String.IsNullOrEmpty githubRef then
    Console.Error.WriteLine
        "This script is only meant to be launched within a CI pipeline"

    Environment.Exit 1

let versionConfigFileName = "version.config"

let versionConfigFile =
    Path.Combine(rootDir.FullName, versionConfigFileName) |> FileInfo

let tagPrefix = "refs/tags/"

let fullVersion =
    if githubRef.StartsWith tagPrefix then
        githubRef.Substring tagPrefix.Length
    else
        let baseVersionTokenString = "BaseVersion="

        let rec ReadBaseVersion(lines: seq<string>) =
            match Seq.tryHead lines with
            | None -> None
            | Some line ->
                if line.StartsWith baseVersionTokenString then
                    line.Substring baseVersionTokenString.Length |> Some
                else
                    ReadBaseVersion <| Seq.tail lines

        let maybeBaseVersion =
            ReadBaseVersion <| File.ReadAllLines versionConfigFile.FullName

        match maybeBaseVersion with
        | None ->
            failwithf
                "%s file should contain a line with %s var set"
                versionConfigFile.Name
                baseVersionTokenString
        | Some baseVersion ->
            let procResult =
                Process.Execute(
                    {
                        Command = "git"
                        Arguments = sprintf "tag %s" baseVersion
                    },
                    Echo.Off
                )

            match procResult.Result with
            | ProcessResultState.Error _ ->
                failwithf
                    "Shouldn't use %s as BaseVersion (in %s) if tag %s already exists (for pushing prereleases)"
                    baseVersion
                    versionConfigFileName
                    baseVersion
            | _ -> ()

            let fullVersion =
                Fsdk.Network.GetNugetPrereleaseVersionFromBaseVersion
                    baseVersion

            fullVersion

let Pack proj =
    // dotnet selects global.json from its working directory, not the project argument.
    let originalDirectory = Directory.GetCurrentDirectory()

    try
        Directory.SetCurrentDirectory(
            Path.Combine(rootDir.FullName, "src", proj)
        )

        Process
            .Execute(
                {
                    Command = "dotnet"
                    Arguments =
                        sprintf
                            "pack %s.fsproj -c Release --output ../../artifacts -property:PackageVersion=%s"
                            proj
                            fullVersion
                },
                Echo.All
            )
            .UnwrapDefault()
        |> ignore
    finally
        Directory.SetCurrentDirectory originalDirectory

let projs = [ "fsxc"; "Fsdk"; "fsx" ]

for proj in projs do
    Pack proj
