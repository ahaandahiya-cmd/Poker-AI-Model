using System.IO;
using System.Xml.Serialization;
namespace Tellbook
{
    static class Seed
    {
        static void Main(string[] args)
        {
            var m=new Memory(); m.Base.Train(5000); m.Group.Train(5000);
            using(var file=File.Create(args[0])) new XmlSerializer(typeof(Memory)).Serialize(file,m);
        }
    }
}
