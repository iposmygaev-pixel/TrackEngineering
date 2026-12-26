using System.Text.Json;
namespace TrackEngineering;
public static class Projects
{
    public static Model Read(string path){
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        var root=doc.RootElement;
        foreach(var key in new[]{"Version","Body","Masses","Wheels","Requirements","Belt"})
            if(!root.TryGetProperty(key,out _))throw new InvalidDataException(key);
        var m=root.Deserialize<Model>()??throw new InvalidDataException();
        m.Validate();return m;
    }
    public static void Save(string path, Model m){
        m.Validate();
        var temp=path+"."+Guid.NewGuid()+".tmp";
        try{
            File.WriteAllText(temp,JsonSerializer.Serialize(m,new JsonSerializerOptions{WriteIndented=true}));
            if(File.Exists(path))File.Copy(path,path+".bak",true);
            File.Move(temp,path,true);
        }finally{File.Delete(temp);}
    }
}
