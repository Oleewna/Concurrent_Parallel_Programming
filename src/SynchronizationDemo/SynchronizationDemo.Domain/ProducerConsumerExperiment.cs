public class ProducerConsumerExperiment
{
    private const int BufferSize = 4;//grandezza della tavola con i piatti
    private const int NProducers = 2;
    private const int NConsumers = 2;
    private const int NumeroRichieste = 20; // numero massimo di richieste

    private const int stopExecution = -1; // far terminare l'esecuzione del software, in quanto altrimenti tutti i consumers e producers continuerebbero all'infinito a fare il loro lavoro

    public void Run()
    {
        //struttura dati utile
        Queue<int> buffer = new();

        var spaziDisponibili = new SemaphoreSlim(BufferSize, BufferSize);
        var elementiDisponibili = new SemaphoreSlim(0, BufferSize);
        var accessoTavola = new SemaphoreSlim(1, 1);//acesso mutualmente esclusivo alla tavola de ciccio con un panino dai 7 cereali; non due , non tre, ma ben 5

        Thread[] produttori = new Thread[NProducers];
        Thread[] consumatori = new Thread[NConsumers];

        int nextId = 0;
        int articoliConsumati = 0; // numero articoli totali consumati durante l'esecuzione fino allo stopExecution
        int articoliProdotti = 0; // numero articoli totali prodotti durante l'esecuzione fino allo stopExecution

        for(int i=0; i<NConsumers; i++)
        {
            int id=i+1;
            consumatori[i]=new Thread(()=> ConsumeSomeProduct(
                id,
                buffer,
                spaziDisponibili,
                elementiDisponibili,
                accessoTavola,
                ref articoliConsumati
            ));

            consumatori[i].Start();
        }

        for(int i=0; i<NProducers; i++)
        {
            // i corrisponde all'id det thread corrente
            int id=i+1;
            produttori[i]=new Thread(()=> ProduceSomeProduct(
                id,
                buffer,
                spaziDisponibili,
                elementiDisponibili,
                accessoTavola,
                ref nextId, //passaggio per riferimento(in memoria), anzichè per copia
                ref articoliProdotti
            ));

            produttori[i].Start();
        }

        // Attendo con il main thread che tutti i produttori terminano la loro esecuzione
        foreach (Thread consumatore in consumatori)
        {
            consumatore.Join();
        }

        // gestibili più facilmente solo con le Join(), ma in questo modo ho una garanzia maggiore
        // ogni consumatore deve ricevere il proprio stop, altrimenti andrebbe in attesa all'infinito
        for(int i=0; i<NConsumers; i++)
        {
            // richiedo lo spazio
            spaziDisponibili.Wait();

            accessoTavola.Wait();

            try
            {
                buffer.Enqueue(stopExecution);
                Console.WriteLine("MAIN THREAD: ho inserito una guardia/sentinella");
            }
            finally
            {
                accessoTavola.Release();
            }

            // risveglio un consumatore che attende un elemento da consumare
            elementiDisponibili.Release();
        }

        // Attendo terminazione dei consumatori e produttori
        foreach (Thread produttore in produttori)
        {
            produttore.Join();
        }

        Console.WriteLine($"FINAL RESULT: \n");
        Console.WriteLine($"Richieste prodotte: {articoliProdotti}");
        Console.WriteLine($"Richieste consumate: {articoliConsumati}");
    }


    private static void ProduceSomeProduct(
        int id, 
        Queue<int> buffer, 
        SemaphoreSlim spaziDisponibili, 
        SemaphoreSlim elementiDisponibili, 
        SemaphoreSlim accessoTavola, 
        ref int nextId,
        ref int articoliProdotti)
    {
        //Finchè il thread non viene fermato o killato(scala-muro, fullbox, finestrella pump head-shot,full-max, + griddy commemorativo)
        while(true)
        {
            // per evitare il fatto che più thread possono creare item identici, devo garantire l'unicità
            int foodItem = Interlocked.Increment(ref nextId);

            if(foodItem > NumeroRichieste)
                break;

            // Attendo uno spazio libero nel buffer
            spaziDisponibili.Wait();
            try
            {
                try{
                accessoTavola.Wait();
                buffer.Enqueue(foodItem); // aggiungo un elemento alla mia coda di produzione(tavola)
                Console.WriteLine($"ProducerId: {id} Item: {foodItem}, Buffer count: {buffer.Count}");
                accessoTavola.Release();
                }
                finally
                {
                    spaziDisponibili.Release();
                }
            }
            catch
            {
                // restituisco lo spazio se qualcosa non è andato a buon fine
                spaziDisponibili.Release();
            }
            elementiDisponibili.Release();
            Thread.Sleep(Random.Shared.Next(100, 250)); // i consumer aspetteranno tempi diversi
        }
    }


    private static void ConsumeSomeProduct(
        int id, 
        Queue<int> buffer, 
        SemaphoreSlim spaziDisponibili, 
        SemaphoreSlim elementiDisponibili, 
        SemaphoreSlim accessoTavola, 
        ref int articoliConsumati)
    {
        // voglio sempre consumare finchè posso
        while(true)
        {
            // evita di accedere alla coda quando è vuota
            elementiDisponibili.Wait();
            int item;
            // rendo mutuamente esclusivo l'accesso alla tavola
            accessoTavola.Wait();

            // tentare di prelevare dalla coda(tavola) un elemento(numero, in caso reale puo essere una brioche)
            try
            {
                item = buffer.Dequeue();
                Console.WriteLine($"Consumato elemento: {item} dal ConsumerId: {id}");
            }
            finally
            {
                // rilascio l'accesso alla tavola dopo aver consumato
                accessoTavola.Release();
            }

            // rilascio semaforo dopo aver eventualmente consumato
            spaziDisponibili.Release();

            if(item == stopExecution)
            {
                Console.WriteLine($"ConsumerId: {id}, termina");
                return;
            }

            Thread.Sleep(Random.Shared.Next(100, 250)); // i consumer aspetteranno tempi diversi
            Interlocked.Increment(ref articoliConsumati);
            Console.WriteLine($"ConsumerId: {id}, termina");
        }
    }
}       