namespace Codelex
{
    class ItemLista
    {
        public int id;
        public string texto;
        public string tipo;

        public ItemLista(int id, string texto, string tipo)
        {
            this.id = id;
            this.texto = texto;
            this.tipo = tipo;
        }

        public override string ToString()
        {
            return texto;
        }
    }
}
