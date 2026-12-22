using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using OledAmbient.Core;
using OledAmbient.Server;

var folder = Path.Combine(Path.GetTempPath(), "OledAmbient-video-test-" + Guid.NewGuid().ToString("N"));
var media = Path.Combine(folder, "media");
var state = Path.Combine(folder, "state");
Directory.CreateDirectory(media);
foreach (var name in new[] { "03.webm", "01.mp4", "02.MP4", "ignored.txt" })
    File.WriteAllText(Path.Combine(media,name),name);
var checks=0;
void Check(bool condition,string message){if(!condition)throw new Exception(message);checks++;}
VideoPlaylist New() => new(media,state);
try
{
    var first=New();
    Check(first.Files.Length==3&&Path.GetFileName(first.Files[first.InitialIndex])=="01.mp4","Filtrar e ordenar vídeos por nome.");
    var second=New();
    Check(Path.GetFileName(second.Files[second.InitialIndex])=="02.MP4","Avançar só ao criar outra execução.");
    var third=New();
    Check(Path.GetFileName(third.Files[third.InitialIndex])=="03.webm","Continuar sequência após reiniciar.");
    Check(New().InitialIndex==0,"Voltar ao primeiro ao terminar a lista.");
    Check(first.InitialIndex==0,"A seleção de uma execução existente permanece fixa.");
    File.Delete(Path.Combine(media,"01.mp4"));
    Check(Path.GetFileName(New().Files[0])=="02.MP4","Recuperar sequência quando o vídeo anterior é removido.");
    File.WriteAllText(Path.Combine(media,"playlist.json"),"[\"03.webm\",\"../external.mp4\",\"missing.mp4\"]");
    var manifest=New();
    Check(manifest.Files.Length==1&&Path.GetFileName(manifest.Files[0])=="03.webm","Manifesto exclui vídeos antigos e caminhos externos.");
    File.WriteAllText(Path.Combine(state,"video-playlist-state.json"),"{broken");
    Check(New().InitialIndex==0,"Estado inválido não interrompe a seleção.");
    var blocked=Path.Combine(folder,"not-a-directory");File.WriteAllText(blocked,"blocked");
    Check(new VideoPlaylist(media,blocked).InitialIndex==0,"Cache indisponível não impede o vídeo.");
    Check(new VideoPlaylist(Path.Combine(folder,"missing"),state).Status=="unavailable","Pasta sem vídeos continua sem lançar erro.");
    var fixedVideo=new VideoPlaylist(media,state,Path.Combine(media,"02.MP4"));
    Check(fixedVideo.Files.Length==1&&fixedVideo.Status=="custom","Manter opção de vídeo único.");

    File.Delete(Path.Combine(media,"playlist.json"));
    var apiState = new NewsStore(Path.Combine(folder,"api"));
    var settings=new Settings{ShowNews=false,VideoPath=media};
    Environment.SetEnvironmentVariable("Logging__LogLevel__Default","Warning");
    for(var session=0;session<2;session++)
    {
        await using var app=await AmbientHost.StartAsync(settings,apiState);
        try
        {
            using var http=new HttpClient{BaseAddress=new Uri(AmbientHost.Address(app))};
            using var initial=JsonDocument.Parse(await http.GetStringAsync("/api/config"));
            var url=initial.RootElement.GetProperty("videoUrl").GetString()!;
            var saved=File.ReadAllText(Path.Combine(apiState.Folder,"video-playlist-state.json"));
            for(var i=0;i<3;i++)
            {
                using var config=JsonDocument.Parse(await http.GetStringAsync("/api/config"));
                Check(config.RootElement.GetProperty("videoUrl").GetString()==url,"Consultar config não troca vídeo.");
                using var request=new HttpRequestMessage(HttpMethod.Get,url);
                request.Headers.Range=new RangeHeaderValue(0,1);
                using var response=await http.SendAsync(request);
                Check(response.StatusCode==HttpStatusCode.PartialContent,"Manter suporte a requisições parciais.");
            }
            Check(File.ReadAllText(Path.Combine(apiState.Folder,"video-playlist-state.json"))==saved,"Reprodução não avança a lista.");
            Check(url.EndsWith("entry="+session),"Nova execução escolhe o próximo vídeo.");
            using var next=await http.PostAsync("/api/video/next",null);
            Check(next.StatusCode==HttpStatusCode.NotFound,"Não existe troca de vídeo durante a execução.");
        }
        finally {await app.StopAsync();}
    }
    Console.WriteLine($"{checks} verificações de seleção por execução e loop fixo passaram.");
}
finally {Directory.Delete(folder,true);}
